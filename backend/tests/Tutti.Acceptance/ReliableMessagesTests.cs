// Traces to: L2-014
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class ReliableMessagesTests : IDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
    private readonly SimulatedNetwork _network;
    private readonly CancellationTokenSource _stop = new();
    private readonly Stopwatch _real = Stopwatch.StartNew();
    private readonly EnvelopeCodec _codec = new(MeshKey.Derive(RandomNumberGenerator.GetBytes(32)));
    private readonly Guid _factory = Guid.NewGuid();

    public ReliableMessagesTests() => _network = new SimulatedNetwork(_time, seed: 14);

    public void Dispose()
    {
        _stop.Cancel();
        // L2-014 AC3: the whole retry ladder runs on the injected clock, in well under a second of real time.
        Assert.True(_real.Elapsed < TimeSpan.FromSeconds(1), $"took {_real.Elapsed}");
    }

    private sealed record End(Guid Id, IMeshTransport Transport, ReliableMessenger Messenger, List<ReceivedMessage> Received, List<Guid> Unreachable);

    private End Start(string name, Action<ReceivedMessage>? afterHandling = null)
    {
        var transport = _network.Join(name);
        var id = Guid.NewGuid();
        var database = new NodeDatabase(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-rm-").FullName));
        database.Initialize();
        var sequences = new SequenceCounter(database);
        var clock = new LedgerClock(_time);
        var unreachable = new List<Guid>();
        var messenger = new ReliableMessenger(new MeshSender(_codec, sequences, clock, _factory, id), transport, sequences, _time, unreachable.Add);
        var received = new List<ReceivedMessage>();
        messenger.Received += m => { lock (received) received.Add(m); return ValueTask.CompletedTask; };
        _ = new MeshInbox(_codec, new MeshMetrics(), new ReplayGuard(_time), clock)
            .RunAsync(transport, async m =>
            {
                await messenger.HandleAsync(m);
                afterHandling?.Invoke(m);
            }, _stop.Token);
        return new End(id, transport, messenger, received, unreachable);
    }

    /// <summary>
    /// Advances by the smallest retry interval (200 ms), returning the fake time the task took. Before each
    /// step it lets the real work settle (<see cref="SettleAsync"/>), so a stall on a loaded machine is not charged to
    /// node time as a lost Ack (130).
    /// </summary>
    private async Task<(T Result, TimeSpan Elapsed)> Drive<T>(Task<T> task)
    {
        var started = _time.GetUtcNow();
        while (!task.IsCompleted)
        {
            await SettleAsync(task);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(200));
            Assert.True(_time.GetUtcNow() - started < TimeSpan.FromSeconds(10), "the send never finished");
        }
        return (await task, _time.GetUtcNow() - started);
    }

    /// <summary>
    /// The one message <paramref name="end"/> acted on. The receiver acknowledges a copy before its handlers run
    /// (<see cref="ReliableMessenger.HandleAsync"/>), so the sender can see Delivered a moment before the handler has
    /// recorded it (130): wait for it in real time, briefly, without moving the clock.
    /// </summary>
    private static async Task<ReceivedMessage> OnlyReceivedAsync(End end)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < TimeSpan.FromMilliseconds(500))
        {
            lock (end.Received) if (end.Received.Count > 0) break;
            await Task.Delay(1);
        }
        await Task.Delay(5); // a second handling, if there were one, would land here
        lock (end.Received) return Assert.Single(end.Received);
    }

    /// <summary>
    /// Waits, for at most 50 ms of real time, until every datagram sent has been read and nothing new has been delivered
    /// for two polls. When the protocol is only waiting on its own timer this takes a few milliseconds, so the whole
    /// retry ladder still runs in well under a second (L2-014 AC3).
    /// </summary>
    private async Task SettleAsync(Task task)
    {
        var waited = Stopwatch.StartNew();
        var last = _network.DeliveredCount;
        var quiet = 0;
        while (!task.IsCompleted && waited.ElapsedMilliseconds < 50)
        {
            await Task.Delay(1);
            var now = _network.DeliveredCount;
            quiet = _network.InboxesEmpty && now == last ? quiet + 1 : 0;
            last = now;
            if (quiet >= 2) return;
        }
    }

    private static Func<string, string, bool> DropFirst(string from, string to, int count)
    {
        var dropped = 0;
        return (f, t) => f == from && t == to && Interlocked.Increment(ref dropped) <= count;
    }

    // L2-014 AC1: a link that drops the first 2 copies still delivers the message once.
    [Fact]
    public async Task A_message_whose_first_two_copies_are_lost_is_delivered_once()
    {
        var a = Start("a");
        var b = Start("b");
        _network.DropWhen = DropFirst("a", "b", 2);

        var (result, elapsed) = await Drive(a.Messenger.SendAsync(b.Id, b.Transport.LocalEndpoint, new EventsRequest(Guid.NewGuid(), 1, 500), _stop.Token));

        Assert.Equal(Delivery.Delivered, result);
        Assert.InRange(elapsed, TimeSpan.FromMilliseconds(600), TimeSpan.FromMilliseconds(1400)); // third attempt at 600 ms
        var got = await OnlyReceivedAsync(b);
        Assert.Equal(a.Id, got.Header.Sender);
        Assert.Equal(500, Assert.IsType<EventsRequest>(got.Message).ToSeq);
    }

    // L2-014 AC1: when the Ack is lost the retry is acknowledged again but acted on only once.
    [Fact]
    public async Task A_retry_after_a_lost_ack_is_acknowledged_but_handled_once()
    {
        var a = Start("a");
        var b = Start("b");
        _network.DropWhen = DropFirst("b", "a", 1);

        var (result, _) = await Drive(a.Messenger.SendAsync(b.Id, b.Transport.LocalEndpoint, new EventsRequest(Guid.NewGuid(), 1, 2), _stop.Token));

        Assert.Equal(Delivery.Delivered, result);
        await OnlyReceivedAsync(b);
        Assert.True(_network.DeliveredTo("b") >= 2, "the retry reached b");
    }

    // L2-014 AC4: a newer message must not displace the first request from duplicate detection.
    [Fact]
    public async Task A_lost_ack_retry_after_a_newer_request_is_acknowledged_without_redelivery()
    {
        var handled = Channel.CreateUnbounded<ReceivedMessage>();
        var a = Start("a");
        var b = Start("b", m => handled.Writer.TryWrite(m));
        _network.DropWhen = DropFirst("b", "a", 1);
        _stop.CancelAfter(TimeSpan.FromMilliseconds(500));

        var origin = Guid.NewGuid();
        Task<Delivery> Send(long seq) => a.Messenger.SendAsync(b.Id, b.Transport.LocalEndpoint,
            new EventsRequest(origin, seq, seq), _stop.Token);

        var first = Send(1);
        var original = await handled.Reader.ReadAsync(_stop.Token);
        Assert.False(first.IsCompleted);
        Assert.Equal(Delivery.Delivered, await Send(2));
        var newer = await handled.Reader.ReadAsync(_stop.Token);

        _time.Advance(TimeSpan.FromMilliseconds(200));
        var retry = await handled.Reader.ReadAsync(_stop.Token);
        Assert.Equal(Delivery.Delivered, await first);

        static ulong Id(ReceivedMessage m) => Assert.IsType<EventsRequest>(m.Message).MessageId;
        Assert.NotEqual(Id(original), Id(newer));
        Assert.Equal(Id(original), Id(retry));
        Assert.NotEqual(original.Header.Sequence, retry.Header.Sequence);
        Assert.Equal([original, newer], b.Received);
    }

    // L2-014 AC2: a peer that never acknowledges fails with PeerUnreachable in no more than 3.5 s, and stays unreachable.
    [Fact]
    public async Task A_silent_peer_is_unreachable_within_three_and_a_half_seconds()
    {
        var a = Start("a");
        var b = Start("b");
        _network.DropWhen = (f, t) => f == "a" && t == "b";

        var (result, elapsed) = await Drive(a.Messenger.SendAsync(b.Id, b.Transport.LocalEndpoint, new EventsRequest(Guid.NewGuid(), 1, 2), _stop.Token));

        Assert.Equal(Delivery.PeerUnreachable, result);
        Assert.InRange(elapsed, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3.5));
        Assert.Equal([b.Id], a.Unreachable);
        Assert.Empty(b.Received);

        // Until its next Announce, sends to it fail at once.
        var (again, quick) = await Drive(a.Messenger.SendAsync(b.Id, b.Transport.LocalEndpoint, new EventsRequest(Guid.NewGuid(), 3, 4), _stop.Token));
        Assert.Equal(Delivery.PeerUnreachable, again);
        Assert.Equal(TimeSpan.Zero, quick);

        _network.DropWhen = null;
        a.Messenger.MarkReachable(b.Id);
        var (after, _) = await Drive(a.Messenger.SendAsync(b.Id, b.Transport.LocalEndpoint, new EventsRequest(Guid.NewGuid(), 5, 6), _stop.Token));
        Assert.Equal(Delivery.Delivered, after);
    }

    // L2-014 AC2: the peer list shows the unreachable flag until the peer's next Announce.
    [Fact]
    public void The_peer_list_shows_unreachable_until_the_next_announce()
    {
        var table = new PeerTable(_time, new FakeRealtimeNotifier());
        var peer = Guid.NewGuid();
        var announce = new Announce("Mac", 1, new IPEndPoint(IPAddress.Parse("10.77.0.2"), 47701), [], 1, 1, true, [], []);
        table.Seen(peer, new IPEndPoint(IPAddress.Parse("10.77.0.2"), 47701), announce);

        table.Unreachable(peer);
        Assert.True(Assert.Single(table.Snapshot()).Unreachable);

        table.Seen(peer, new IPEndPoint(IPAddress.Parse("10.77.0.2"), 47701), announce);
        Assert.False(Assert.Single(table.Snapshot()).Unreachable);
    }
}
