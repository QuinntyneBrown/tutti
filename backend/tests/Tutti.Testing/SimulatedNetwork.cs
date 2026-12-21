using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Tutti.Node.Seams;

namespace Tutti.Testing;

/// <summary>
/// An in-memory network for many nodes in one process (L2-057 AC2). Delivery is seeded and
/// repeatable: <see cref="LossRate"/> drops datagrams per receiver, <see cref="Latency"/> delays them
/// on the injected <see cref="TimeProvider"/>, and <see cref="Partition"/> splits members into groups
/// that cannot reach each other until <see cref="Heal"/>.
/// </summary>
public sealed class SimulatedNetwork(TimeProvider time, int seed)
{
    private readonly Lock _gate = new();
    private readonly Random _random = new(seed);
    private readonly Dictionary<string, SimulatedTransport> _members = [];
    private Dictionary<string, int>? _groups;
    private int _nextHost = 10;
    private int _delivered;

    public double LossRate { get; set; }

    /// <summary>Scripted loss: return true to drop the datagram from one member to another.</summary>
    public Func<string, string, bool>? DropWhen { get; set; }
    /// <summary>Drop only group traffic, preserving directed messages between the same peers.</summary>
    public Func<string, string, bool>? DropMulticastWhen { get; set; }
    public Action<ReadOnlyMemory<byte>>? ObserveUnicast { get; set; }
    public TimeSpan Latency { get; set; }
    public int DeliveredCount => Volatile.Read(ref _delivered);

    /// <summary>Every member has read every datagram delivered to it: nothing waits in an inbox.</summary>
    public bool InboxesEmpty
    {
        get
        {
            lock (_gate) return _members.Values.All(m => m.Inbox.Reader.Count == 0);
        }
    }

    /// <summary>How many datagrams have been delivered to one member.</summary>
    public int DeliveredTo(string name)
    {
        lock (_gate) return _members.TryGetValue(name, out var m) ? Volatile.Read(ref m.Delivered) : 0;
    }

    /// <summary>Bytes one member has put on the wire; a multicast counts once, as on a real network (L2-051).</summary>
    public long SentBytes(string name)
    {
        lock (_gate) return _members.TryGetValue(name, out var m) ? Interlocked.Read(ref m.SentBytes) : 0;
    }

    public IMeshTransport Join(string name)
    {
        lock (_gate)
        {
            var endpoint = new IPEndPoint(IPAddress.Parse($"10.77.0.{_nextHost++}"), 47701);
            var transport = new SimulatedTransport(this, name, endpoint);
            _members[name] = transport;
            return transport;
        }
    }

    /// <summary>
    /// Gives a member a new address, as joining another Wi-Fi network does (L2-044 AC1). Its sockets are bound to the
    /// old address, so it sends and receives nothing until it rebinds.
    /// </summary>
    public void Readdress(string name)
    {
        lock (_gate)
        {
            var member = _members[name];
            member.Pending = new IPEndPoint(IPAddress.Parse($"10.77.0.{_nextHost++}"), 47701);
            member.Stale = true;
        }
    }

    /// <summary>The member's computer sleeps: it sends and receives nothing (L2-044 AC2).</summary>
    public void Sleep(string name)
    {
        lock (_gate) _members[name].Asleep = true;
    }

    /// <summary>The member wakes. Its sockets lost their group membership while asleep, so it hears nothing until it rebinds.</summary>
    public void Wake(string name)
    {
        lock (_gate)
        {
            _members[name].Asleep = false;
            _members[name].Stale = true;
        }
    }

    public void Leave(string name)
    {
        lock (_gate) _members.Remove(name);
    }

    public void Partition(params string[][] groups)
    {
        lock (_gate)
            _groups = groups.SelectMany((g, i) => g.Select(n => (n, i))).ToDictionary(x => x.n, x => x.i);
    }

    public void Heal()
    {
        lock (_gate) _groups = null;
    }

    private void Send(SimulatedTransport from, IPEndPoint? to, ReadOnlyMemory<byte> payload)
    {
        List<SimulatedTransport> receivers;
        lock (_gate)
        {
            if (from.Stale || from.Asleep) return;
            Interlocked.Add(ref from.SentBytes, payload.Length);
            receivers = _members.Values
                .Where(m => !m.Stale && !m.Asleep)
                .Where(m => m != from && (to is null || m.LocalEndpoint.Equals(to)) && CanReach(from.Name, m.Name))
                .Where(m => to is not null || DropMulticastWhen?.Invoke(from.Name, m.Name) != true)
                .Where(m => DropWhen is null || !DropWhen(from.Name, m.Name))
                .Where(_ => LossRate <= 0 || _random.NextDouble() >= LossRate)
                .ToList();
        }

        if (to is not null) ObserveUnicast?.Invoke(payload);
        var copy = payload.ToArray();
        foreach (var receiver in receivers)
        {
            var datagram = new ReceivedDatagram(from.LocalEndpoint, copy, to is null);
            if (Latency <= TimeSpan.Zero) Deliver(receiver, datagram);
            else
            {
                ITimer? timer = null;
                timer = time.CreateTimer(_ => { Deliver(receiver, datagram); timer?.Dispose(); }, null, Latency, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void Deliver(SimulatedTransport receiver, ReceivedDatagram datagram)
    {
        if (receiver.Inbox.Writer.TryWrite(datagram))
        {
            Interlocked.Increment(ref _delivered);
            Interlocked.Increment(ref receiver.Delivered);
        }
    }

    private bool CanReach(string a, string b) =>
        _groups is null || !_groups.TryGetValue(a, out var ga) || !_groups.TryGetValue(b, out var gb) || ga == gb;

    private sealed class SimulatedTransport(SimulatedNetwork network, string name, IPEndPoint endpoint) : IMeshTransport
    {
        public string Name { get; } = name;
        public IPEndPoint LocalEndpoint { get; private set; } = endpoint;
        public IPEndPoint? Pending { get; set; }
        public bool Stale { get; set; }
        public bool Asleep { get; set; }
        public int Rebinds;

        public void Rebind(IReadOnlyList<Tutti.Node.Mesh.ChosenInterface> interfaces)
        {
            lock (network._gate)
            {
                if (Pending is { } next) LocalEndpoint = next;
                (Pending, Stale) = (null, false);
                Rebinds++;
            }
        }
        public Channel<ReceivedDatagram> Inbox { get; } = Channel.CreateUnbounded<ReceivedDatagram>();
        public int Delivered;
        public long SentBytes;

        public ValueTask SendMulticastAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
        {
            network.Send(this, null, datagram);
            return ValueTask.CompletedTask;
        }

        public ValueTask SendUnicastAsync(IPEndPoint to, ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
        {
            network.Send(this, to, datagram);
            return ValueTask.CompletedTask;
        }

        public async IAsyncEnumerable<ReceivedDatagram> ReceiveAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            while (await Inbox.Reader.WaitToReadAsync(cancellationToken))
                while (Inbox.Reader.TryRead(out var datagram))
                    yield return datagram;
        }
    }
}
