using System.Net;
using Tutti.Node.Factory;
using Tutti.Node.Mesh;
using Tutti.Node.Agents;
using Tutti.Node.Health;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Node.Worker;

namespace Tutti.Node.Presence;

public enum PeerStatus { Online, Suspect, Offline, Incompatible }

/// <summary>One peer as the node last saw it (L2-008, L2-009).</summary>
public sealed record Peer(
    Guid NodeId,
    string Name,
    PeerStatus Status,
    string Address,
    int Port,
    int ProtocolVersion,
    IReadOnlyList<string> Capabilities,
    int TotalSlots,
    int FreeSlots,
    bool Accepting,
    IReadOnlyList<Guid> RunningJobs,
    DateTimeOffset LastSeen,
    bool ClockSkew,
    bool Unreachable = false,
    int? Cpu = null,
    int? LatencyMs = null)
{
    // Local evidence of interruptions that can occur between lease checks.
    internal DateTimeOffset ContactSince { get; init; } = LastSeen;
}

/// <summary>The peers of the current factory and their liveness (L2-009).</summary>
public sealed class PeerTable(TimeProvider time, IRealtimeNotifier notifier)
{
    public static readonly TimeSpan SuspectAfter = TimeSpan.FromSeconds(7);
    public static readonly TimeSpan OfflineAfter = TimeSpan.FromSeconds(15);
    private static readonly string[] Scope = ["peers"];

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Peer> _peers = [];
    private readonly HashSet<Guid> _departed = [];
    private readonly Dictionary<Guid, DateTimeOffset> _lastActivity = [];
    private readonly Dictionary<Guid, (Guid Node, DateTimeOffset Beat, bool Suspect)> _runs = [];

    // The ledger can arrive through a third node. It proves activity, never route or slot availability.
    public void ObserveRun(JobState job)
    {
        bool changed;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            changed = _runs.Remove(job.JobId, out var previous)
                && _peers[previous.Node].Status != PeerStatus.Online;
            if (job is { Status: JobStatus.Running, Node: { } node, LastHeartbeatAt: { } beat }
                && _peers.TryGetValue(node, out var peer) && !_departed.Contains(node)
                && peer.Status != PeerStatus.Incompatible && beat > peer.LastSeen
                && beat - now <= JobWorker.HeartbeatEvery && now - beat < OfflineAfter)
            {
                // Never extend the window into the future for a slightly fast worker clock.
                if (beat > now) beat = now;
                _runs[job.JobId] = (node, beat, now - beat >= SuspectAfter);
                if (beat > _lastActivity.GetValueOrDefault(node)) _lastActivity[node] = beat;
                changed |= peer.Status != PeerStatus.Online;
            }
        }
        if (changed) notifier.Publish(Scope);
    }

    public bool HasMissingAnnouncements()
    {
        lock (_gate)
        {
            var now = time.GetUtcNow();
            return _runs.Values.Any(run => _peers[run.Node].Status == PeerStatus.Offline
                && now - run.Beat < SuspectAfter);
        }
    }

    // Only the read APIs use this projection. Keep Snapshot() authoritative for mesh decisions.
    public IReadOnlyList<Peer> DisplaySnapshot() => Snapshot(includeActivity: true);

    private Peer WithActivity(Peer peer, DateTimeOffset now)
    {
        if (peer.Status is PeerStatus.Online or PeerStatus.Incompatible ||
            !_lastActivity.TryGetValue(peer.NodeId, out var last)) return peer;
        var runs = _runs.Where(r => r.Value.Node == peer.NodeId && now - r.Value.Beat < OfflineAfter).ToList();
        if (runs.Count == 0)
            return peer with { LastSeen = last, RunningJobs = [], FreeSlots = peer.TotalSlots, Cpu = null, LatencyMs = null };
        var latest = runs.Max(r => r.Value.Beat);
        return peer with
        {
            Status = now - latest < SuspectAfter ? PeerStatus.Online : PeerStatus.Suspect,
            LastSeen = latest, RunningJobs = runs.Select(r => r.Key).Order().ToArray(),
            Accepting = false, FreeSlots = Math.Max(0, peer.TotalSlots - runs.Count),
            Cpu = null, LatencyMs = null
        };
    }

    private void ForgetRuns(Guid node)
    {
        if (!_lastActivity.Remove(node)) return;
        foreach (var id in _runs.Where(r => r.Value.Node == node).Select(r => r.Key).ToList())
            _runs.Remove(id);
    }

    /// <summary>Peers whose last datagram was rejected for clock skew; set by presence from its replay guard.</summary>
    public Func<IReadOnlyCollection<Guid>> Skewed { get; set; } = () => [];

    /// <summary>Records an authenticated Announce: the peer is online at once (L2-009 AC2).</summary>
    private readonly Dictionary<Guid, (DateTimeOffset? Group, DateTimeOffset? Direct, DateTimeOffset? Receipt)> _paths = [];

    // Only an echoed prefix proves that our outbound multicast reached this peer.
    internal Peer[] WithoutGroupReceipt()
    {
        lock (_gate)
        {
            var cutoff = time.GetUtcNow() - SuspectAfter;
            return _peers.Values.Where(p => p.Status is PeerStatus.Online or PeerStatus.Suspect &&
                !(_paths.GetValueOrDefault(p.NodeId).Receipt > cutoff)).ToArray();
        }
    }

    public object PathEvidence(Guid peer)
    {
        lock (_gate)
        {
            var (group, direct, receipt) = _paths.GetValueOrDefault(peer);
            bool Fresh(DateTimeOffset? at) => at.HasValue && time.GetUtcNow() - at.Value < SuspectAfter;
            return new
            {
                group,
                direct,
                receipt,
                reason = Fresh(group) && Fresh(receipt) ? "reciprocal" :
                Fresh(direct) && !Fresh(group) ? "direct-only" : Fresh(group) ? "return-unknown" : "unknown"
            };
        }
    }

    public void Seen(Guid sender, IPEndPoint from, Announce announce, bool group = true, bool receipt = false, int? latencyMs = null)
    {
        var endpoint = announce.Endpoint.Address.Equals(IPAddress.Any) ? new IPEndPoint(from.Address, announce.Endpoint.Port) : announce.Endpoint;
        bool changed;
        lock (_gate)
        {
            _peers.TryGetValue(sender, out var old);
            _departed.Remove(sender);
            ForgetRuns(sender);
            var effectiveLatency = latencyMs ?? (old is { Status: PeerStatus.Online or PeerStatus.Suspect } ? old.LatencyMs : null);
            var peer = new Peer(sender, announce.NodeName, PeerStatus.Online, endpoint.Address.ToString(), endpoint.Port, announce.ProtocolVersion,
                announce.Capabilities, announce.TotalSlots, announce.FreeSlots, announce.Accepting, announce.RunningJobs, time.GetUtcNow(), false,
                Cpu: announce.CpuPercent, LatencyMs: effectiveLatency);
            if (old is { Status: PeerStatus.Online, Unreachable: false } && peer.LastSeen - old.LastSeen < SuspectAfter)
                peer = peer with { ContactSince = old.ContactSince };
            var path = _paths.GetValueOrDefault(sender);
            _paths[sender] = (group ? peer.LastSeen : path.Group, group ? path.Direct : peer.LastSeen, receipt ? peer.LastSeen : path.Receipt);
            changed = old is null || !SameView(old, peer);
            _peers[sender] = peer;
        }
        if (changed) notifier.Publish(Scope);
    }

    public event Action<Guid>? DeliveryFailed;

    /// <summary>Directed messages to the peer failed (L2-014 AC2); cleared by its next Announce.</summary>
    public void Unreachable(Guid sender)
    {
        lock (_gate)
        {
            if (!_peers.TryGetValue(sender, out var old) || old.Unreachable) return;
            _peers[sender] = old with { Unreachable = true };
        }
        DeliveryFailed?.Invoke(sender);
        notifier.Publish(Scope);
    }

    /// <summary>A datagram on another major version from this factory (L2-013).</summary>
    public void Incompatible(Guid sender, IPEndPoint from, int version)
    {
        lock (_gate)
        {
            _peers.TryGetValue(sender, out var old);
            // The datagram is not authenticated: it never overrides a peer that authenticated messages keep alive.
            if (old is { Status: PeerStatus.Online or PeerStatus.Suspect }) return;
            _departed.Add(sender);
            ForgetRuns(sender);
            var peer = new Peer(sender, old?.Name ?? "", PeerStatus.Incompatible, from.Address.ToString(), old?.Port ?? from.Port, version,
                [], 0, 0, false, [], time.GetUtcNow(), false);
            var changed = old is null || old.Status != PeerStatus.Incompatible || old.ProtocolVersion != version;
            _peers[sender] = peer;
            if (!changed) return;
        }
        notifier.Publish(Scope);
    }

    /// <summary>A Leave: the peer is offline at once.</summary>
    public void Left(Guid sender)
    {
        lock (_gate)
        {
            if (!_peers.TryGetValue(sender, out var old) || !_departed.Add(sender)) return;
            ForgetRuns(sender);
            _peers[sender] = old with { Status = PeerStatus.Offline };
        }
        notifier.Publish(Scope);
    }

    /// <summary>Moves peers to suspect or offline by the age of their last message (L2-009 AC1, AC3).</summary>
    public void Evaluate()
    {
        var now = time.GetUtcNow();
        var changed = false;
        lock (_gate)
        {
            foreach (var (id, run) in _runs.ToList())
            {
                var age = now - run.Beat;
                if (age >= OfflineAfter) _runs.Remove(id);
                else if (age >= SuspectAfter && !run.Suspect) _runs[id] = (run.Node, run.Beat, true);
                else continue;
                changed = true;
            }
            foreach (var peer in _peers.Values.ToList())
            {
                if (peer.Status == PeerStatus.Offline) continue;
                var age = now - peer.LastSeen;
                var status = peer.Status == PeerStatus.Incompatible
                    ? (age >= OfflineAfter ? PeerStatus.Offline : PeerStatus.Incompatible)
                    : age >= OfflineAfter ? PeerStatus.Offline : age >= SuspectAfter ? PeerStatus.Suspect : PeerStatus.Online;
                if (status == peer.Status) continue;
                _peers[peer.NodeId] = peer with { Status = status };
                changed = true;
            }
        }
        if (changed) notifier.Publish(Scope);
    }

    /// <summary>Forgets every peer, when the node leaves its factory.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            if (_peers.Count == 0) return;
            _peers.Clear();
            _departed.Clear();
            _lastActivity.Clear();
            _runs.Clear();
            _paths.Clear();
        }
        notifier.Publish(Scope);
    }

    internal Peer[] CheckTargets()
    {
        var skewed = Skewed();
        lock (_gate)
            return _peers.Values.Where(p => !_departed.Contains(p.NodeId) && !skewed.Contains(p.NodeId) &&
                p.Status != PeerStatus.Incompatible && _paths.ContainsKey(p.NodeId))
                .OrderBy(p => p.LastSeen).Take(32).ToArray();
    }

    public IReadOnlyList<Peer> Snapshot() => Snapshot(includeActivity: false);

    private IReadOnlyList<Peer> Snapshot(bool includeActivity)
    {
        var now = time.GetUtcNow();
        var skewed = Skewed();
        lock (_gate)
            return _peers.Values
                .Select(p => (includeActivity ? WithActivity(p, now) : p) with { ClockSkew = skewed.Contains(p.NodeId) })
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.NodeId)
                .ToList();
    }


    private static bool SameView(Peer a, Peer b) =>
        a.Status == b.Status && a.Name == b.Name && a.Address == b.Address && a.Port == b.Port
        && a.ProtocolVersion == b.ProtocolVersion && a.TotalSlots == b.TotalSlots && a.FreeSlots == b.FreeSlots
        && a.Accepting == b.Accepting && a.Capabilities.SequenceEqual(b.Capabilities) && a.RunningJobs.SequenceEqual(b.RunningJobs)
        && a.Cpu == b.Cpu && a.LatencyMs == b.LatencyMs;
}

/// <summary>Builds this node's Announce from its current state (L2-008).</summary>
public sealed class LocalAnnouncement(CurrentNode current, Settings.NodeCapabilities capabilities, Settings.NodeSettingsStore settings, JobWorker worker,
    LedgerStore store, TimeProvider time, Agents.AgentRegistry agents, ICpuSampler? cpu = null)
{
    /// <summary>Digest entries per announcement, so it fits one datagram; with more origins, announcements take turns (L2-017).</summary>
    public const int MaxDigestEntries = 20;
    private int _digestOffset;

    public Announce Build(IPEndPoint endpoint)
    {
        var slots = worker.Slots;
        var running = worker.RunningJobIds;
        return new Announce(
            current.Identity?.Name ?? Environment.MachineName,
            EnvelopeLayout.ProtocolVersion,
            endpoint,
            [.. capabilities.All, "tutti:" + HealthReport.Version, .. agents.Suspensions, .. agents.SignInExpiries],  // L2-102, L2-271, L2-337
            slots,
            worker.FreeSlots, // held for an update: peers take the work (L2-279)
            !worker.Stopped && settings.Current.Accepting, // L2-024 AC1
            running.Where(id => !store.IsLocalOnly(id)).ToArray(),
            Digest: NextDigest(), // L2-017
            CpuPercent: cpu?.ReadPercent(), // L2-039 AC6
            SentAtMs: unchecked((uint)time.GetUtcNow().ToUnixTimeMilliseconds()));
    }

    private IReadOnlyList<DigestEntry> NextDigest()
    {
        var digest = store.Digest();
        if (digest.Count <= MaxDigestEntries) return digest;
        var start = Interlocked.Add(ref _digestOffset, MaxDigestEntries) - MaxDigestEntries;
        return Enumerable.Range(0, MaxDigestEntries).Select(i => digest[(int)((uint)(start + i) % digest.Count)]).ToList();
    }
}

/// <summary>Wakes the announce loop so this node announces at once, for example after a network change (L2-044).</summary>
public sealed class AnnounceSignal
{
    private TaskCompletionSource _next = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when <see cref="Now"/> is next called.</summary>
    public Task Next => Volatile.Read(ref _next).Task;

    public void Now() => Interlocked.Exchange(ref _next, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
}

/// <summary>Announces this node and tracks its peers while it is a member of a factory (L2-008, L2-009).</summary>
public sealed class PresenceService(
    AnnounceSignal announceNow,
    CurrentFactory factory,
    NodeHealth health,
    CurrentNode current,
    IServiceProvider services,
    PeerTable peers,
    LedgerStore store,
    LocalAnnouncement local,
    MeshMetrics metrics,
    LedgerClock clock,
    SequenceCounter sequences,
    MeshSession session,
    TimeProvider time,
    ILogger<PresenceService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan Jitter = TimeSpan.FromMilliseconds(250);
    public static readonly TimeSpan LivenessTick = TimeSpan.FromMilliseconds(500);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            FactoryMembership membership;
            try
            {
                membership = await factory.WaitAsync(stoppingToken);
                while (!health.CanJoinMesh || current.Identity is null) await Task.Delay(LivenessTick, time, stoppingToken);
            }
            catch (OperationCanceledException) { return; }

            await RunMembershipAsync(membership, current.Identity!.NodeId, stoppingToken);
        }
    }

    private async Task RunMembershipAsync(FactoryMembership membership, Guid self, CancellationToken stoppingToken)
    {
        using var scope = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        void OnChanged(FactoryMembership? now) { if (!ReferenceEquals(now, membership)) scope.Cancel(); }
        // A rotation is the same factory under a new key: the session goes on (L2-007).
        void OnRotated(FactoryMembership now) => membership = now;
        store.JobChanged += peers.ObserveRun;
        factory.Rotated += OnRotated;
        factory.Changed += OnChanged;
        try
        {
            if (!ReferenceEquals(factory.Membership, membership)) return;

            var transport = services.GetRequiredService<IMeshTransport>();
            var codec = new EnvelopeCodec(membership.FactoryId, MeshKey.Derive(membership.Secret), time);
            if (membership.RetiredFactoryId is { } retiredId && membership.RetiredSecret is { } retired)
                codec.Retire(retiredId, MeshKey.Derive(retired)); // L2-007: recognise the previous key as stale
            var sender = new MeshSender(codec, sequences, clock, membership.FactoryId, self, metrics);
            var guard = new ReplayGuard(time);
            peers.Skewed = () => guard.SkewedPeers;
            var inbox = new MeshInbox(codec, metrics, guard, clock, new PeerRateLimiter(time), logger);
            var messenger = new ReliableMessenger(sender, transport, sequences, time, peers.Unreachable);
            var transfers = new TransferService(sender, transport, messenger, time, metrics);
            session.Set(new ActiveMesh(membership.FactoryId, self, sender, messenger, transfers, transport, codec));
            var rotation = services.GetRequiredService<SecretRotationService>();
            var receipts = new GroupReceipts(time);
            var peerStamps = new Dictionary<Guid, (uint SentAtMs, long HeardAtMs)>();
            var answeredStale = new Dictionary<Guid, DateTimeOffset>();
            var selfPrefix = GroupReceipts.Prefix(self);

            List<RttEcho> BuildEchoes()
            {
                var nowMs = time.GetUtcNow().ToUnixTimeMilliseconds();
                lock (peerStamps)
                {
                    var stale = peerStamps.Where(kv => nowMs - kv.Value.HeardAtMs > 10_000).Select(kv => kv.Key).ToList();
                    foreach (var k in stale) peerStamps.Remove(k);
                    return peerStamps.Take(32)
                        .Select(kv => new RttEcho(
                            GroupReceipts.Prefix(kv.Key),
                            kv.Value.SentAtMs,
                            (uint)Math.Clamp(nowMs - kv.Value.HeardAtMs, 0, uint.MaxValue)))
                        .ToList();
                }
            }

            Announce AttachExtras(Announce baseAnnounce, uint[]? heard = null)
            {
                const int maxBody = EnvelopeLayout.DefaultMaxDatagram - EnvelopeLayout.Overhead;
                var candidate = baseAnnounce;
                if (heard is { Length: > 0 })
                {
                    var withHeard = candidate with { HeardPrefixes = heard };
                    if (MessageBodies.Write(withHeard).Length <= maxBody) candidate = withHeard;
                }
                var echoes = BuildEchoes();
                if (echoes.Count > 0)
                {
                    var baseLen = MessageBodies.Write(candidate).Length;
                    var room = (maxBody - baseLen) / 12;
                    if (room > 0)
                    {
                        var fitted = echoes.Count <= room ? echoes : echoes.Take(room).ToList();
                        var withEchoes = candidate with { RttEchoes = fitted };
                        if (MessageBodies.Write(withEchoes).Length <= maxBody) candidate = withEchoes;
                    }
                }
                return candidate;
            }
            // L2-007 AC1: a new secret from a peer, under the current key.
            messenger.Received += async m =>
            {
                if (m.Message is SecretRotation r) await rotation.ApplyAsync(r, codec, scope.Token);
            };
            logger.LogInformation("Presence started in factory {Factory} ({FactoryId})", membership.Name, membership.FactoryId);

            async ValueTask Handle(ReceivedMessage m)
            {
                if (m.Header.Sender == self || !codec.Knows(m.Header.FactoryId)) return;
                if (await messenger.HandleAsync(m)) return; // Acks and directed messages (L2-014)
                if (await transfers.HandleAsync(m)) return; // chunks (L2-015)
                switch (m.Message)
                {
                    case PathCheck check:
                        await services.GetRequiredService<DirectChecks>().Receive(m, check, scope.Token);
                        break;
                    case Announce announce:
                        messenger.MarkReachable(m.Header.Sender);
                        var nowMs = time.GetUtcNow().ToUnixTimeMilliseconds();
                        if (announce.SentAtMs is { } stamp)
                        {
                            lock (peerStamps)
                            {
                                peerStamps[m.Header.Sender] = (stamp, nowMs);
                                if (peerStamps.Count > 128) peerStamps.Clear();
                            }
                        }
                        int? latencyMs = null;
                        if (announce.RttEchoes is { Count: > 0 } echoes)
                        {
                            foreach (var echo in echoes)
                            {
                                if (echo.PeerPrefix != selfPrefix) continue;
                                var elapsed = unchecked((uint)nowMs - echo.EchoSentAtMs);
                                if (elapsed >= echo.HoldMs)
                                {
                                    var rtt = elapsed - echo.HoldMs;
                                    if (rtt <= 60_000) latencyMs = (int)rtt;
                                }
                                break;
                            }
                        }
                        peers.Seen(m.Header.Sender, m.From, announce, m.ViaGroup,
                            announce.HeardPrefixes?.Contains(selfPrefix) == true, latencyMs);
                        if (m.ViaGroup && receipts.ShouldReply(m.Header.Sender, announce, self))
                        {
                            try
                            {
                                var reply = sender.Seal(AttachExtras(local.Build(transport.LocalEndpoint)));
                                await transport.SendUnicastAsync(m.From, reply, scope.Token);
                            }
                            catch (MessageTooLargeException ex)
                            {
                                logger.LogWarning("Presence reply too large: {Error}", ex.Message);
                            }
                        }
                        await session.RaiseBroadcastAsync(m); // its digest drives anti-entropy (L2-017)
                        break;
                    case Leave:
                        peers.Left(m.Header.Sender);
                        break;
                    case KeyRetired when m.Header.FactoryId == codec.SealFactoryId:
                        // L2-007 AC3: this node missed a rotation.
                        if (!factory.SecretChanged)
                        {
                            logger.LogWarning("The factory secret has changed: a peer says this computer's key is retired. Enter a new join code.");
                            services.GetRequiredService<FactoryService>().MarkSecretChanged();
                        }
                        break;
                    default:
                        await session.RaiseBroadcastAsync(m); // e.g. ledger events (L2-017)
                        break;
                }
            }

            var token = scope.Token;
            var loops = new[]
            {
                AnnounceLoopAsync(transport, sender, receipts, AttachExtras, new Random(self.GetHashCode()), token),
                inbox.RunAsync(transport, Handle, token, (from, header) =>
                {
                    if (header.Sender != self && codec.Knows(header.FactoryId))
                        peers.Incompatible(header.Sender, from, header.Version);
                    return ValueTask.CompletedTask;
                },
                async (from, header) =>
                {
                    // L2-007 AC3: tell a sender still on a retired key, at most once every 10 s.
                    var now = time.GetUtcNow();
                    lock (answeredStale)
                    {
                        if (answeredStale.TryGetValue(header.Sender, out var last) && now - last < TimeSpan.FromSeconds(10)) return;
                        answeredStale[header.Sender] = now;
                        if (answeredStale.Count > 1024) answeredStale.Clear();
                    }
                    await transport.SendUnicastAsync(from, sender.SealUnder(header.FactoryId, new KeyRetired()), token);
                }),
                LivenessLoopAsync(token),
                transfers.RunAsync(token),
            };
            try { await Task.WhenAll(loops); }
            catch (OperationCanceledException) { }

            // Leaving the factory or stopping the node: tell the peers at once (L2-009).
            try { await transport.SendMulticastAsync(sender.Seal(new Leave()), CancellationToken.None); }
            catch (Exception ex) { logger.LogDebug(ex, "Could not send Leave"); }
        }
        finally
        {
            factory.Changed -= OnChanged;
            store.JobChanged -= peers.ObserveRun;
            factory.Rotated -= OnRotated;
            session.Set(null);
            peers.Skewed = () => [];
            peers.Clear();
        }
    }

    private async Task AnnounceLoopAsync(IMeshTransport transport, MeshSender sender, GroupReceipts receipts, Func<Announce, uint[]?, Announce> attachExtras, Random random, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                var now = announceNow.Next;
                try
                {
                    var announcement = attachExtras(local.Build(transport.LocalEndpoint), receipts.Recent());
                    await transport.SendMulticastAsync(sender.Seal(announcement), token);
                }
                catch (MessageTooLargeException ex)
                {
                    logger.LogWarning("This node's announcement does not fit in one datagram: {Error}", ex.Message);
                }
                var jitter = TimeSpan.FromMilliseconds(random.Next(-(int)Jitter.TotalMilliseconds, (int)Jitter.TotalMilliseconds + 1));
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
                await Task.WhenAny(Task.Delay(Interval + jitter, time, wait.Token), now); // or at once when asked (L2-044)
                wait.Cancel();
                token.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task LivenessLoopAsync(CancellationToken token)
    {
        try
        {
            using var timer = new PeriodicTimer(LivenessTick, time);
            while (await timer.WaitForNextTickAsync(token)) peers.Evaluate();
        }
        catch (OperationCanceledException) { }
    }
}
