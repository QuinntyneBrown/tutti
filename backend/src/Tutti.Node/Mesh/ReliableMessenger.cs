using System.Net;
using Tutti.Node.Seams;

namespace Tutti.Node.Mesh;

public enum Delivery { Delivered, PeerUnreachable }

/// <summary>Acknowledged, retried unicast messages, acted on once by the receiver (L2-014).</summary>
public sealed class ReliableMessenger(
    MeshSender sender,
    IMeshTransport transport,
    SequenceCounter sequences,
    TimeProvider time,
    Action<Guid>? onUnreachable = null)
{
    public static readonly TimeSpan[] Backoff = [TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(800), TimeSpan.FromMilliseconds(1600)];
    public static readonly TimeSpan FinalWait = TimeSpan.FromMilliseconds(400);
    public const int Attempts = 5;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<ulong, (Guid Peer, TaskCompletionSource Acked)> _pending = new();
    private readonly Lock _gate = new();
    private readonly HashSet<Guid> _unreachable = [];
    private readonly Dictionary<Guid, SequenceWindow> _seen = [];

    /// <summary>A directed message from a peer, raised once per message ID.</summary>
    public event Func<ReceivedMessage, ValueTask>? Received;

    public async Task<Delivery> SendAsync(Guid peer, IPEndPoint to, DirectedMessage message, CancellationToken cancellationToken)
    {
        lock (_gate) if (_unreachable.Contains(peer)) return Delivery.PeerUnreachable;

        var id = sequences.Next();
        var stamped = message with { MessageId = id };
        var acked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = (peer, acked);
        try
        {
            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                // Each attempt is a new envelope, so the receiver's replay window never drops a retry (L2-014).
                await transport.SendUnicastAsync(to, sender.Seal(stamped), cancellationToken);
                var wait = attempt < Backoff.Length ? Backoff[attempt] : FinalWait;
                using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var delay = Task.Delay(wait, time, timer.Token);
                if (await Task.WhenAny(acked.Task, delay) == acked.Task)
                {
                    timer.Cancel();
                    return Delivery.Delivered;
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            lock (_gate) _unreachable.Add(peer);
            onUnreachable?.Invoke(peer);
            return Delivery.PeerUnreachable;
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    /// <summary>Handles Acks and directed messages; returns false for anything else.</summary>
    public async ValueTask<bool> HandleAsync(ReceivedMessage received)
    {
        switch (received.Message)
        {
            case Ack ack:
                if (_pending.TryGetValue(ack.AckedSequence, out var waiter) && waiter.Peer == received.Header.Sender)
                    waiter.Acked.TrySetResult();
                return true;

            case DirectedMessage directed:
                // Every copy is acknowledged, in case an earlier Ack was lost; the application sees it once.
                await transport.SendUnicastAsync(received.From, sender.Seal(new Ack(directed.MessageId)));
                bool first;
                lock (_gate)
                {
                    if (!_seen.TryGetValue(received.Header.Sender, out var window)) _seen[received.Header.Sender] = window = new SequenceWindow();
                    first = window.TryAccept(directed.MessageId);
                }
                if (first && Received is { } handlers)
                    foreach (var handler in handlers.GetInvocationList().Cast<Func<ReceivedMessage, ValueTask>>())
                        await handler(received);
                return true;

            default:
                return false;
        }
    }

    public bool IsUnreachable(Guid peer)
    {
        lock (_gate) return _unreachable.Contains(peer);
    }

    /// <summary>The peer announced itself again: directed traffic may be tried again.</summary>
    public void MarkReachable(Guid peer)
    {
        lock (_gate) _unreachable.Remove(peer);
    }
}

/// <summary>The current membership's mesh pipeline, while presence runs (L2-014).</summary>
public sealed record ActiveMesh(Guid FactoryId, Guid NodeId, MeshSender Sender, ReliableMessenger Messenger, TransferService Transfers, IMeshTransport Transport,
    EnvelopeCodec? Codec = null);

public sealed class MeshSession
{
    private volatile ActiveMesh? _current;

    public ActiveMesh? Current => _current;

    /// <summary>A membership's mesh started (or stopped, with null): services attach their handlers to it.</summary>
    public event Action<ActiveMesh?>? Changed;

    /// <summary>A multicast message that presence does not handle itself, such as <see cref="LedgerEvents"/>.</summary>
    public event Func<ReceivedMessage, ValueTask>? Broadcast;

    public async ValueTask RaiseBroadcastAsync(ReceivedMessage received)
    {
        if (Broadcast is not { } handlers) return;
        foreach (var handler in handlers.GetInvocationList().Cast<Func<ReceivedMessage, ValueTask>>()) await handler(received);
    }

    public void Set(ActiveMesh? mesh)
    {
        _current = mesh;
        Changed?.Invoke(mesh);
    }
}
