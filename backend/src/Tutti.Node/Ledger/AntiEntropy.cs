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
    ILogger<AntiEntropy> logger) : BackgroundService
{
    public const int MaxBatchEvents = 1000;
    public const int MaxBatchBytes = 1024 * 1024;
    public const int MaxServe = 10_000;
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (long To, DateTimeOffset Until)> _open = [];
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
    public static IReadOnlyList<byte[]> Split(IReadOnlyList<LedgerEvent> events)
    {
        var batches = new List<byte[]>();
        var current = new List<LedgerEvent>();
        long bytes = 2; // [ and ]
        foreach (var e in events)
        {
            var size = JsonSerializer.SerializeToUtf8Bytes(e, LedgerJson.Options).Length + 1; // and a comma
            if (current.Count > 0 && (current.Count == MaxBatchEvents || bytes + size > MaxBatchBytes))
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
            if (mesh is null || ReferenceEquals(mesh, _attached)) return;
            _attached = mesh;
            _open.Clear();
        }
        mesh.Messenger.Received += m => OnRequestAsync(mesh, m);
    }

    // A peer's digest: ask for each gap that has no open request.
    private ValueTask OnBroadcastAsync(ReceivedMessage received)
    {
        if (received.Message is not Announce { Digest.Count: > 0 } announce || session.Current is not { } mesh) return ValueTask.CompletedTask;
        var now = time.GetUtcNow();
        var mine = store.Digest();
        foreach (var gap in Gaps(mine, announce.Digest))
        {
            lock (_gate)
            {
                if (_open.TryGetValue(gap.Origin, out var open) && now < open.Until && open.To >= gap.From) continue;
                _open[gap.Origin] = (gap.To, now + RequestTimeout);
            }
            var to = PeerEndpoint(received);
            _ = RequestAsync(mesh, received.Header.Sender, to, gap);
        }
        // Requests that the digest now covers are done.
        lock (_gate)
            foreach (var d in mine)
                if (_open.TryGetValue(d.Origin, out var open) && d.Sequence >= open.To) _open.Remove(d.Origin);
        return ValueTask.CompletedTask;
    }

    private IPEndPoint PeerEndpoint(ReceivedMessage received)
    {
        var peer = peers.Snapshot().FirstOrDefault(p => p.NodeId == received.Header.Sender);
        return peer is not null && IPAddress.TryParse(peer.Address, out var address) ? new IPEndPoint(address, peer.Port) : received.From;
    }

    private async Task RequestAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, Gap gap)
    {
        try
        {
            var delivery = await mesh.Messenger.SendAsync(peer, to, new EventsRequest(gap.Origin, gap.From, gap.To), CancellationToken.None);
            if (delivery != Delivery.Delivered) lock (_gate) _open.Remove(gap.Origin);
        }
        catch (Exception ex)
        {
            lock (_gate) _open.Remove(gap.Origin);
            logger.LogDebug(ex, "Could not request events of {Origin}", gap.Origin);
        }
    }

    // A peer asks for events: answer in batches, without holding up the receive loop.
    private ValueTask OnRequestAsync(ActiveMesh mesh, ReceivedMessage received)
    {
        if (received.Message is EventsRequest request && request.FromSeq >= 1 && request.ToSeq >= request.FromSeq)
            _ = ServeAsync(mesh, received.Header.Sender, received.From, request);
        return ValueTask.CompletedTask;
    }

    private async Task ServeAsync(ActiveMesh mesh, Guid peer, IPEndPoint to, EventsRequest request)
    {
        try
        {
            var events = store.Range(request.Origin, request.FromSeq, request.ToSeq, MaxServe);
            if (events.Count == 0) return;
            var batches = Split(events);
            logger.LogInformation("Served {Count} events of {Origin} to {Peer} in {Batches} batches", events.Count, request.Origin, peer, batches.Count);
            foreach (var batch in batches)
            {
                var outcome = await mesh.Transfers.SendAsync(peer, to, TransferKind.LedgerBatch, batch, CancellationToken.None);
                if (outcome != TransferOutcome.Completed)
                {
                    logger.LogInformation("Stopped serving events of {Origin} to {Peer}: {Outcome}", request.Origin, peer, outcome);
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not serve events of {Origin} to {Peer}", request.Origin, peer);
        }
    }
}
