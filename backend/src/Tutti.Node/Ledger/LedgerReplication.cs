using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;

namespace Tutti.Node.Ledger;

/// <summary>
/// Ledger events on the wire (L2-017): a JSON array of events in <see cref="LedgerJson"/> form, the same shape the
/// ledger stores. It is the payload of a <see cref="LedgerEvents"/> multicast and of a <see cref="TransferKind.LedgerBatch"/> transfer.
/// </summary>
public static class LedgerBatch
{
    public static byte[] ToBytes(IReadOnlyList<LedgerEvent> events) =>
        JsonSerializer.SerializeToUtf8Bytes(events, LedgerJson.Options);

    /// <summary>Null when the payload is not a batch of known events: peer input is never trusted (L2-046).</summary>
    public static IReadOnlyList<LedgerEvent>? Parse(byte[] payload)
    {
        try
        {
            var events = JsonSerializer.Deserialize<List<LedgerEvent?>>(payload, LedgerJson.Options);
            return events is null || events.Any(e => e is null) ? null : events.Cast<LedgerEvent>().ToList();
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// The events that this version knows, and where the others stand, which a newer version may have written (L2-360).
    /// Null when the payload is not a list.
    /// </summary>
    public static (IReadOnlyList<LedgerEvent> Known, IReadOnlyList<(Guid Origin, long Sequence)> Unknown)? Read(byte[] payload)
    {
        if (Parse(payload) is { } all) return (all, []);
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return null;
            var known = new List<LedgerEvent>();
            var unknown = new List<(Guid, long)>();
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (One(item) is { } e) known.Add(e);
                else unknown.Add(item.ValueKind == JsonValueKind.Object
                    && item.TryGetProperty("origin", out var origin) && origin.ValueKind == JsonValueKind.String && origin.TryGetGuid(out var id)
                    && item.TryGetProperty("sequence", out var sequence) && sequence.ValueKind == JsonValueKind.Number && sequence.TryGetInt64(out var at)
                    ? (id, at) : (Guid.Empty, 0));
            }
            return (known, unknown);
        }
        catch (JsonException) { return null; }
    }

    private static LedgerEvent? One(JsonElement item)
    {
        try { return item.Deserialize<LedgerEvent>(LedgerJson.Options); }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException) { return null; }
    }
}

/// <summary>
/// Replicates the ledger over the mesh (L2-017, L2-020 AC1). Each event this node records is multicast as soon as it is
/// committed (L2-018); one too large for a datagram goes to every online or suspect peer as a chunked transfer (L2-015).
/// Events from peers, by multicast or transfer, pass <see cref="RemoteEventGate"/> and are stored idempotently, which
/// raises the usual <c>jobs</c> and <c>job:&lt;id&gt;</c> scopes (L2-033). An event that misses a peer, or that is written
/// while there is no mesh, is repaired by anti-entropy (045).
/// </summary>
public sealed class LedgerReplicator(
    LocalLedger ledger,
    MeshSession session,
    PeerTable peers,
    RemoteEventGate gate,
    MeshMetrics metrics,
    TimeProvider time,
    ILogger<LedgerReplicator> logger) : BackgroundService
{
    /// <summary>
    /// Claim intents and claims are sent this many times in all, <see cref="RepeatEvery"/> apart, inside the 300 ms claim
    /// window: a lost one would let two nodes each think they won (L2-045). Copies are stored once.
    /// </summary>
    public const int ClaimCopies = 3;

    /// <summary>
    /// Every other event is sent twice, <see cref="RepeatEvery"/> apart (L2-050 AC1): with 2 % loss, one copy misses some
    /// peer for about half of all jobs in a 32-node factory, and anti-entropy would take seconds to repair it.
    /// </summary>
    public const int EventCopies = 2;
    public static readonly TimeSpan RepeatEvery = TimeSpan.FromMilliseconds(60);

    private readonly Channel<LedgerEvent> _outbox = Channel.CreateUnbounded<LedgerEvent>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Lock _gate = new();
    private ActiveMesh? _attached;
    private int _pending;

    /// <summary>
    /// Waits until every event recorded so far has been published, or the timeout passes; leaving the factory
    /// sends its last events this way before the key is gone (L2-006). Polls in real time, so a fake clock never stalls it.
    /// </summary>
    public async Task<bool> FlushAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (Volatile.Read(ref _pending) > 0)
        {
            if (DateTime.UtcNow > deadline) return false;
            await Task.Delay(5);
        }
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        void OnRecorded(LedgerEvent e)
        {
            Interlocked.Increment(ref _pending);
            if (!_outbox.Writer.TryWrite(e)) Interlocked.Decrement(ref _pending);
        }
        ledger.Recorded += OnRecorded;
        session.Broadcast += OnBroadcastAsync;
        session.Changed += Attach;
        Attach(session.Current);
        try
        {
            var reader = _outbox.Reader;
            while (await reader.WaitToReadAsync(stoppingToken))
                while (reader.TryRead(out var e))
                {
                    try { await PublishAsync(e, stoppingToken); }
                    finally { Interlocked.Decrement(ref _pending); }
                }
        }
        catch (OperationCanceledException) { }
        finally
        {
            ledger.Recorded -= OnRecorded;
            session.Broadcast -= OnBroadcastAsync;
            session.Changed -= Attach;
        }
    }

    private async Task PublishAsync(LedgerEvent e, CancellationToken ct)
    {
        if (session.Current is not { } mesh) return; // not a member: anti-entropy brings peers up to date later
        var payload = LedgerBatch.ToBytes([e]);
        try
        {
            await mesh.Transport.SendMulticastAsync(mesh.Sender.Seal(new LedgerEvents(payload)), ct);
            _ = RepeatAsync(mesh, payload, e is JobClaimIntent or JobClaimed ? ClaimCopies : EventCopies, ct);
            if (e is not JobHeartbeat)
                await SendDirectCopiesAsync(mesh, payload, ct);
            return;
        }
        catch (MessageTooLargeException) { }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not multicast ledger event {Origin}/{Sequence}", e.Origin, e.Sequence);
            return;
        }

        // Too large for one datagram (a long prompt): a transfer to each peer, not awaited, so the outbox keeps moving.
        foreach (var peer in peers.Snapshot().Where(p => p.Status is PeerStatus.Online or PeerStatus.Suspect))
        {
            if (!IPAddress.TryParse(peer.Address, out var address)) continue;
            _ = SendAsync(mesh, peer.NodeId, new IPEndPoint(address, peer.Port), payload, e);
        }
    }

    // L2-017 AC5: one copy per unconfirmed peer, no retry loop and no new event.
    // Receivers use the same admission and deduplication path as multicast.
    private async ValueTask SendDirectCopiesAsync(ActiveMesh mesh, byte[] payload, CancellationToken ct)
    {
        foreach (var peer in peers.WithoutGroupReceipt())
        {
            if (!ReferenceEquals(session.Current, mesh)) return;
            if (!IPAddress.TryParse(peer.Address, out var address)) continue;
            try
            {
                var copy = mesh.Sender.Seal(new LedgerEvents(payload));
                await mesh.Transport.SendUnicastAsync(new IPEndPoint(address, peer.Port), copy, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Direct ledger copy to {Peer} failed, digest repair remains available", peer.NodeId);
            }
        }
    }

    // Each copy is sealed afresh, so the replay guard takes it as a new datagram.
    private async Task RepeatAsync(ActiveMesh mesh, byte[] payload, int copies, CancellationToken ct)
    {
        try
        {
            for (var copy = 1; copy < copies; copy++)
            {
                await Task.Delay(RepeatEvery, time, ct);
                await mesh.Transport.SendMulticastAsync(mesh.Sender.Seal(new LedgerEvents(payload)), ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { logger.LogDebug(ex, "Could not repeat a ledger event"); }
    }

    private async Task SendAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, byte[] payload, LedgerEvent e)
    {
        try
        {
            var outcome = await mesh.Transfers.SendAsync(peer, to, TransferKind.LedgerBatch, payload, CancellationToken.None);
            if (outcome != TransferOutcome.Completed)
                logger.LogInformation("Ledger event {Origin}/{Sequence} did not reach {Peer}: {Outcome}", e.Origin, e.Sequence, peer, outcome);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not send ledger event {Origin}/{Sequence} to {Peer}", e.Origin, e.Sequence, peer);
        }
    }

    private void Attach(ActiveMesh? mesh)
    {
        lock (_gate)
        {
            if (mesh is null || ReferenceEquals(mesh, _attached)) return;
            _attached = mesh;
        }
        mesh.Transfers.Completed += OnTransferAsync;
    }

    private ValueTask OnBroadcastAsync(ReceivedMessage received)
    {
        if (received.Message is LedgerEvents events) Admit(received.Header.Sender, events.Payload);
        return ValueTask.CompletedTask;
    }

    private ValueTask OnTransferAsync(CompletedTransfer transfer)
    {
        if (transfer.Kind == TransferKind.LedgerBatch) Admit(transfer.Sender, transfer.Payload);
        return ValueTask.CompletedTask;
    }

    private void Admit(Guid sender, byte[] payload)
    {
        if (LedgerBatch.Read(payload) is not { } batch)
        {
            metrics.Rejected(RemoteEventGate.InvalidEvent);
            logger.LogWarning("Rejected a ledger batch from {Peer}: not a list of known events", sender);
            return;
        }
        foreach (var (origin, sequence) in batch.Unknown) gate.Refuse(origin, sequence, "not a known event");
        if (batch.Known.Count == 0) return;
        try { gate.Admit(batch.Known); }
        catch (Exception ex) { logger.LogError(ex, "Could not store ledger events from {Peer}", sender); }
    }
}
