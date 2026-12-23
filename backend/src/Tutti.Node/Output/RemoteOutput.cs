using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Tutti.Node.Mesh;
using Tutti.Node.Worker;

namespace Tutti.Node.Output;

/// <summary>
/// One piece of a job's output sent over the mesh (L2-038 AC1), as the JSON payload of a
/// <see cref="TransferKind.Output"/> transfer. <see cref="Event"/> is <c>snapshot</c> (replace), <c>output</c> (append)
/// or <c>end</c>, the same events as the local output stream.
/// </summary>
public sealed record OutputFrame(Guid Subscription, Guid JobId, string Event, IReadOnlyList<OutputLine> Lines)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public byte[] ToBytes() => JsonSerializer.SerializeToUtf8Bytes(this, Json);

    /// <summary>Null when the payload is not a frame: peer input is never trusted (L2-046).</summary>
    public static OutputFrame? Parse(byte[] payload)
    {
        try
        {
            var frame = JsonSerializer.Deserialize<OutputFrame>(payload, Json);
            return frame is { Event: "snapshot" or "output" or "end", Lines: not null } ? frame : null;
        }
        catch (JsonException) { return null; }
    }
}

/// <summary>
/// The node running a job serves its output to peers that ask (L2-038 AC1). A <see cref="SubscribeOutput"/> starts a
/// subscription: the recorded lines go out as one or more frames (the first is <c>snapshot</c>), then each batch of new
/// lines while the run is active here, then <c>end</c>. Frames are transfers (L2-015), sent one at a time so they arrive
/// in order. A subscription lasts <see cref="Lease"/> unless the subscriber renews it, and ends on
/// <see cref="UnsubscribeOutput"/>, at the end of the run, or when the subscriber can no longer be reached.
/// </summary>
public sealed class RemoteOutputPublisher(OutputLog output, Ledger.LedgerStore ledger, TimeProvider time, ILogger<RemoteOutputPublisher> logger)
{
    public static readonly TimeSpan Lease = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan LeaseCheck = TimeSpan.FromMilliseconds(500);

    /// <summary>The most line text in one frame; a long log goes as several frames, each under the 4 MiB transfer cap.</summary>
    public const int MaxFrameBytes = 512 * 1024;

    private readonly Lock _gate = new();
    private readonly Dictionary<(Guid Peer, Guid Subscription), Subscription> _subscriptions = [];

    public int ActiveSubscriptions
    {
        get { lock (_gate) return _subscriptions.Count; }
    }

    public void Attach(ActiveMesh mesh) => mesh.Messenger.Received += m => OnDirectedAsync(mesh, m);

    private ValueTask OnDirectedAsync(ActiveMesh mesh, ReceivedMessage received)
    {
        var peer = received.Header.Sender;
        switch (received.Message)
        {
            case SubscribeOutput subscribe:
            {
                if (ledger.GetJob(subscribe.JobId) is not { Draft.LocalOnly: false }) break;
                Subscription? started = null;
                lock (_gate)
                {
                    if (_subscriptions.TryGetValue((peer, subscribe.Subscription), out var live))
                        live.Until = time.GetUtcNow() + Lease;
                    else if (!subscribe.Renew)
                        _subscriptions[(peer, subscribe.Subscription)] = started = new Subscription(subscribe.JobId, time.GetUtcNow() + Lease);
                }
                if (started is not null) _ = Task.Run(() => PumpAsync(mesh, peer, received.From, subscribe.Subscription, started));
                break;
            }
            case UnsubscribeOutput unsubscribe:
                lock (_gate)
                    if (_subscriptions.Remove((peer, unsubscribe.Subscription), out var ended)) ended.Stop.Cancel();
                break;
        }
        return ValueTask.CompletedTask;
    }

    private async Task PumpAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, Guid id, Subscription subscription)
    {
        var ct = subscription.Stop.Token;
        var watchdog = WatchLeaseAsync(subscription, ct);
        try
        {
            using var lines = output.Subscribe(subscription.JobId);
            var first = true;
            foreach (var part in Split(lines.Snapshot))
            {
                if (!await SendAsync(mesh, peer, to, new OutputFrame(id, subscription.JobId, first ? "snapshot" : "output", part), ct)) return;
                first = false;
            }
            if (lines.Live is { } live)
            {
                while (await live.WaitToReadAsync(ct))
                {
                    var batch = new List<OutputLine>();
                    while (live.TryRead(out var line)) batch.Add(line);
                    foreach (var part in Split(batch))
                        if (part.Count > 0 && !await SendAsync(mesh, peer, to, new OutputFrame(id, subscription.JobId, "output", part), ct)) return;
                }
            }
            await SendAsync(mesh, peer, to, new OutputFrame(id, subscription.JobId, "end", []), ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { logger.LogWarning(ex, "Output subscription for job {JobId} failed", subscription.JobId); }
        finally
        {
            lock (_gate)
                if (_subscriptions.TryGetValue((peer, id), out var current) && ReferenceEquals(current, subscription))
                    _subscriptions.Remove((peer, id));
            await subscription.Stop.CancelAsync();
            try { await watchdog; } catch (OperationCanceledException) { }
        }
    }

    private async Task<bool> SendAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, OutputFrame frame, CancellationToken ct) =>
        await mesh.Transfers.SendAsync(peer, to, TransferKind.Output, frame.ToBytes(), ct) == TransferOutcome.Completed;

    private async Task WatchLeaseAsync(Subscription subscription, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(LeaseCheck, time);
        while (await timer.WaitForNextTickAsync(ct))
        {
            DateTimeOffset until;
            lock (_gate) until = subscription.Until;
            if (time.GetUtcNow() < until) continue;
            await subscription.Stop.CancelAsync(); // L2-038: nobody renewed it
            return;
        }
    }

    /// <summary>The lines in frames of at most <see cref="MaxFrameBytes"/> of text; one empty frame for no lines.</summary>
    private static IEnumerable<IReadOnlyList<OutputLine>> Split(IReadOnlyList<OutputLine> lines)
    {
        var part = new List<OutputLine>();
        var size = 0;
        foreach (var line in lines)
        {
            var bytes = Encoding.UTF8.GetByteCount(line.Text) + 64;
            if (part.Count > 0 && size + bytes > MaxFrameBytes)
            {
                yield return part;
                (part, size) = ([], 0);
            }
            part.Add(line);
            size += bytes;
        }
        yield return part;
    }

    private sealed class Subscription(Guid jobId, DateTimeOffset until)
    {
        public Guid JobId { get; } = jobId;
        public DateTimeOffset Until { get; set; } = until;
        public CancellationTokenSource Stop { get; } = new();
    }
}

/// <summary>
/// This node's side of a peer's output (L2-038 AC1): subscribes, renews the lease every <see cref="RenewEvery"/>,
/// hands each frame to the stream that asked, and unsubscribes when the stream is disposed.
/// </summary>
public sealed class RemoteOutputClient(MeshSession session, TimeProvider time)
{
    public static readonly TimeSpan RenewEvery = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<(Guid Peer, Guid Subscription), Channel<OutputFrame>> _open = new();

    public void Attach(ActiveMesh mesh) => mesh.Transfers.Completed += OnCompletedAsync;

    private ValueTask OnCompletedAsync(CompletedTransfer transfer)
    {
        if (transfer.Kind != TransferKind.Output || OutputFrame.Parse(transfer.Payload) is not { } frame) return ValueTask.CompletedTask;
        if (_open.TryGetValue((transfer.Sender, frame.Subscription), out var channel)) channel.Writer.TryWrite(frame);
        return ValueTask.CompletedTask;
    }

    /// <summary>Subscribes to the job's output on the peer; null when there is no mesh or the peer does not answer.</summary>
    public async Task<RemoteOutputStream?> OpenAsync(Guid peer, IPEndPoint to, Guid jobId, CancellationToken ct)
    {
        if (session.Current is not { } mesh) return null;
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<OutputFrame>(new UnboundedChannelOptions { SingleReader = true });
        _open[(peer, id)] = channel;
        if (await mesh.Messenger.SendAsync(peer, to, new SubscribeOutput(id, jobId, Renew: false), ct) != Delivery.Delivered)
        {
            _open.TryRemove((peer, id), out _);
            return null;
        }

        var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _ = RenewAsync(mesh, peer, to, id, jobId, channel, stop.Token);
        return new RemoteOutputStream(channel.Reader, () =>
        {
            stop.Cancel();
            stop.Dispose();
            if (_open.TryRemove((peer, id), out _))
                _ = mesh.Messenger.SendAsync(peer, to, new UnsubscribeOutput(id), CancellationToken.None);
        });
    }

    private async Task RenewAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, Guid id, Guid jobId, Channel<OutputFrame> channel, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                await Task.Delay(RenewEvery, time, ct);
                if (await mesh.Messenger.SendAsync(peer, to, new SubscribeOutput(id, jobId, Renew: true), ct) != Delivery.Delivered)
                {
                    channel.Writer.TryComplete(); // the peer is gone: the stream ends
                    return;
                }
            }
        }
        catch (OperationCanceledException) { }
    }
}

/// <summary>The frames of one output subscription; dispose to unsubscribe.</summary>
public sealed class RemoteOutputStream(ChannelReader<OutputFrame> frames, Action dispose) : IDisposable
{
    public ChannelReader<OutputFrame> Frames { get; } = frames;

    public void Dispose() => dispose();
}

/// <summary>Attaches the output publisher and client to each membership's mesh.</summary>
public sealed class RemoteOutputAttachment(MeshSession session, RemoteOutputPublisher publisher, RemoteOutputClient client) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        session.Changed += Attach;
        Attach(session.Current);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        session.Changed -= Attach;
        return Task.CompletedTask;
    }

    private readonly Lock _gate = new();
    private ActiveMesh? _attached;

    private void Attach(ActiveMesh? mesh)
    {
        lock (_gate)
        {
            if (mesh is null || ReferenceEquals(mesh, _attached)) return;
            _attached = mesh;
        }
        publisher.Attach(mesh);
        client.Attach(mesh);
    }
}
