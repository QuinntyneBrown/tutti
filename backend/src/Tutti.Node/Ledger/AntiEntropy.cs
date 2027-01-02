using System.Net;
using System.Text.Json;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;

namespace Tutti.Node.Ledger;

/// <summary>An origin whose events a peer holds from <see cref="From"/> to <see cref="To"/> and this node lacks (L2-017).</summary>
public sealed record Gap(Guid Origin, long From, long To);

/// <summary>
/// Anti-entropy reconciliation (L2-017). Each peer's <see cref="Announce"/> carries its digest; where a peer is ahead,
/// this node sends <see cref="EventsRequest"/> and the peer answers with <see cref="TransferKind.LedgerBatch"/> transfers
/// of at most 1000 events and 1 MiB, which <see cref="LedgerReplicator"/> admits through <see cref="RemoteEventGate"/>.
/// </summary>
public sealed class AntiEntropy(
    LedgerStore store,
    MeshSession session,
    PeerTable peers,
    TimeProvider time,
    Api.RecoveryHistory history,
    RemoteEventGate gate,
    ILogger<AntiEntropy> logger) : BackgroundService
{
    public const int MaxBatchEvents = 1000;
    public const int MaxBatchBytes = 1024 * 1024;
    public const int MaxServe = 10_000;
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    public sealed record RangeState(Guid Peer, Guid Origin, long Contiguous, long To, DateTimeOffset Progress, int Retries, DateTimeOffset Until);
    public sealed record PeerReceipt(Guid Peer, long Contiguous, DateTimeOffset ObservedAt);
    private readonly Dictionary<Guid, PeerReceipt> _receipts = [];
    public PeerReceipt[] PeerReceipts() { lock (_gate) return [.. _receipts.Values]; }
    private readonly Dictionary<Guid, RangeState> _open = [];
    private readonly HashSet<(Guid Peer, Guid Origin)> _serving = [];
    private readonly SemaphoreSlim _requestSlots = new(8, 8);
    private readonly Dictionary<(Guid Peer, Guid Origin), (long From, int Target)> _targets = [];

    // The requester repeats its first missing sequence until the replica has durable progress.
    public int BatchTarget(Guid peer, Guid origin, long from)
    {
        lock (_gate)
        {
            var key = (peer, origin);
            var target = MaxBatchBytes;
            if (_targets.TryGetValue(key, out var last))
            {
                if (last.From == from) target = last.Target == MaxBatchBytes ? 16 * 1024 : 4 * 1024;
            }
            else if (_targets.Count >= 128) _targets.Remove(_targets.Keys.First());
            _targets[key] = (from, target);
            return target;
        }
    }

    public RangeState[] Pending() { lock (_gate) return _open.Values.ToArray(); }
    private ActiveMesh? _attached;

    /// <summary>Each origin where <paramref name="theirs"/> is ahead of <paramref name="mine"/>.</summary>
    public static IReadOnlyList<Gap> Gaps(IReadOnlyList<DigestEntry> mine, IReadOnlyList<DigestEntry> theirs)
    {
        var held = mine.GroupBy(d => d.Origin).ToDictionary(g => g.Key, g => g.Max(d => d.Sequence));
        return theirs
            .Where(t => t.Sequence > held.GetValueOrDefault(t.Origin))
            .Select(t => new Gap(t.Origin, held.GetValueOrDefault(t.Origin) + 1, t.Sequence))
            .ToList();
    }

    /// <summary>Encoded <see cref="LedgerBatch"/>es of at most 1000 events and at most 1 MiB each (L2-017 AC3).</summary>
    public static IReadOnlyList<byte[]> Split(IReadOnlyList<LedgerEvent> events, int targetBytes = MaxBatchBytes)
    {
        var batches = new List<byte[]>();
        var current = new List<LedgerEvent>();
        long bytes = 2; // [ and ]
        foreach (var e in events)
        {
            var size = JsonSerializer.SerializeToUtf8Bytes(e, LedgerJson.Options).Length + 1; // and a comma
            if (current.Count > 0 && (current.Count == MaxBatchEvents || bytes + size > Math.Min(targetBytes, MaxBatchBytes)))
            {
                batches.Add(LedgerBatch.ToBytes(current));
                (current, bytes) = ([], 2);
            }
            current.Add(e);
            bytes += size;
        }
        if (current.Count > 0) batches.Add(LedgerBatch.ToBytes(current));
        return batches;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        session.Broadcast += OnBroadcastAsync;
        session.Changed += Attach;
        Attach(session.Current);
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) { }
        finally
        {
            session.Broadcast -= OnBroadcastAsync;
            session.Changed -= Attach;
        }
    }

    private void Attach(ActiveMesh? mesh)
    {
        lock (_gate)
        {
            if (ReferenceEquals(mesh, _attached)) return;
            _attached = mesh;
            _open.Clear();
            _receipts.Clear();
            _targets.Clear();
        }
        if (mesh is null) return;
        mesh.Messenger.Received += m => OnRequestAsync(mesh, m);
    }

    // A peer's digest: ask for each gap that has no open request.
    private ValueTask OnBroadcastAsync(ReceivedMessage received)
    {
        if (received.Message is not Announce { Digest.Count: > 0 } announce || session.Current is not { } mesh) return ValueTask.CompletedTask;
        var now = time.GetUtcNow();
        // A digest may rotate through origins. Only an explicit entry updates its observation time.
        foreach (var entry in announce.Digest.Where(d => d.Origin == mesh.NodeId && d.Sequence >= 0))
        {
            lock (_gate)
            {
                if (!ReferenceEquals(mesh, _attached)) return ValueTask.CompletedTask;
                var peer = received.Header.Sender;
                if (_receipts.Count >= 128 && !_receipts.ContainsKey(peer))
                    _receipts.Remove(_receipts.MinBy(p => p.Value.ObservedAt).Key);
                _receipts[peer] = new(peer, entry.Sequence, now);
            }
        }
        var mine = store.Digest();
        foreach (var behind in Gaps(mine, announce.Digest))
        {
            var gap = behind;
            // L2-360: a refused event must not hold back those after it, nor be sent again and again.
            if (gate.Refused(gap.Origin) is { } refused && refused.Contains(gap.From))
            {
                if (store.NextMissing(gap.Origin, gap.From - 1, gap.To, refused) is not { } next)
                {
                    lock (_gate) _open.Remove(gap.Origin);
                    continue;
                }
                gap = gap with { From = next };
            }
            lock (_gate)
            {
                _open.TryGetValue(gap.Origin, out var open);
                var stalled = open is not null && open.Contiguous >= gap.From - 1;
                if (stalled && now < open!.Until) continue;
                if (open is null && _open.Count >= 128)
                    _open.Remove(_open.MinBy(kv => kv.Value.Until).Key);
                if (open is not null && !stalled)
                    LogProgress(open, gap.From - 1, now);
                var retries = stalled ? Math.Min(open!.Retries + 1, 10) : 0;
                if (retries > 0) history.Record("sync-retry", retries, received.Header.Sender);
                var wait = RequestTimeout * (1 << Math.Min(retries, 3));
                _open[gap.Origin] = new(received.Header.Sender, gap.Origin, gap.From - 1, gap.To,
                    stalled ? open!.Progress : now, retries, now + wait);
            }
            var to = PeerEndpoint(received);
            _ = RequestAsync(mesh, received.Header.Sender, to, gap);
        }
        // Requests that the digest now covers are done.
        lock (_gate)
            foreach (var d in mine)
                if (_open.TryGetValue(d.Origin, out var open) && d.Sequence >= open.To)
                {
                    LogProgress(open, d.Sequence, now);
                    _open.Remove(d.Origin);
                }
        return ValueTask.CompletedTask;
    }

    private void LogProgress(RangeState previous, long through, DateTimeOffset now) =>
        logger.LogInformation("Applied contiguous events of {Origin} from {From} through {Through} after {ElapsedMs} ms",
            previous.Origin, previous.Contiguous + 1, through, (now - previous.Progress).TotalMilliseconds);

    private IPEndPoint PeerEndpoint(ReceivedMessage received)
    {
        var peer = peers.Snapshot().FirstOrDefault(p => p.NodeId == received.Header.Sender);
        return peer is not null && IPAddress.TryParse(peer.Address, out var address) ? new IPEndPoint(address, peer.Port) : received.From;
    }

    private async Task RequestAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, Gap gap)
    {
        if (!_requestSlots.Wait(0)) return;
        try
        {
            var delivery = await mesh.Messenger.SendAsync(peer, to, new EventsRequest(gap.Origin, gap.From, gap.To), CancellationToken.None);
            if (delivery != Delivery.Delivered) logger.LogDebug("Ledger request pending backoff for {Origin}", gap.Origin);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not request events of {Origin}", gap.Origin);
        }
        finally { _requestSlots.Release(); }
    }

    // A peer asks for events: answer in batches, without holding up the receive loop.
    private ValueTask OnRequestAsync(ActiveMesh mesh, ReceivedMessage received)
    {
        if (received.Message is EventsRequest request && request.FromSeq >= 1 && request.ToSeq >= request.FromSeq)
        {
            lock (_gate)
                if (_serving.Count >= 4 || !_serving.Add((received.Header.Sender, request.Origin))) return ValueTask.CompletedTask;
            _ = ServeAsync(mesh, received.Header.Sender, received.From, request);
        }
        return ValueTask.CompletedTask;
    }

    private async Task ServeAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, EventsRequest request)
    {
        try
        {
            if (!ReferenceEquals(session.Current, mesh)) return;
            var events = store.Range(request.Origin, request.FromSeq, request.ToSeq, MaxServe);
            if (events.Count == 0) return;
            var target = BatchTarget(peer, request.Origin, request.FromSeq);
            var batches = Split(events, target);
            logger.LogInformation("Prepared {Count} events of {Origin} from {From} for {Peer}, target {Target} bytes, payload {Bytes} bytes",
                events.Count, request.Origin, request.FromSeq, peer, target, batches.Sum(b => (long)b.Length));
            long acknowledged = 0, retransmitted = 0;
            foreach (var batch in batches)
            {
                if (!ReferenceEquals(session.Current, mesh)) return;
                var outcome = await mesh.Transfers.SendAsync(peer, to, TransferKind.LedgerBatch, batch, CancellationToken.None,
                    bytes => retransmitted += bytes);
                if (outcome != TransferOutcome.Completed)
                {
                    logger.LogInformation("Stopped serving events of {Origin} to {Peer}: {Outcome}, acknowledged {Bytes} bytes, interrupted batch {PendingBytes} bytes, retransmitted {Repeated} bytes",
                        request.Origin, peer, outcome, acknowledged, batch.Length, retransmitted);
                    return;
                }
                acknowledged += batch.Length;
            }
            logger.LogInformation("Served {Count} events of {Origin} to {Peer} in {Batches} batches, acknowledged {Bytes} bytes, retransmitted {Repeated} bytes",
                events.Count, request.Origin, peer, batches.Count, acknowledged, retransmitted);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not serve events of {Origin} to {Peer}", request.Origin, peer);
        }
        finally { lock (_gate) _serving.Remove((peer, request.Origin)); }
    }
}
