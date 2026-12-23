// Traces to: L2-008, L2-009, L2-012
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Api;
using Tutti.Node.Factory;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Ledger;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class PresenceTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public PresenceTests() => _network = new SimulatedNetwork(_time, seed: 8);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name, FactoryMembership? factory = null)
    {
        var node = new TestNode().OnNetwork(_network, _time, name);
        _nodes.Add(node);
        if (factory is not null) node.JoinFactory(factory);
        return node;
    }

    private static Guid IdOf(TestNode node) =>
        node.Services.GetRequiredService<Tutti.Node.Storage.CurrentNode>().Identity!.NodeId;

    private static async Task<List<JsonElement>> Peers(TestNode node) =>
        (await node.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/peers"))!;

    private static async Task<JsonElement?> PeerOf(TestNode node, TestNode peer)
    {
        var id = IdOf(peer);
        return (await Peers(node)).Cast<JsonElement?>().FirstOrDefault(p => p!.Value.GetProperty("nodeId").GetGuid() == id);
    }

    private static async Task<string?> StatusOf(TestNode node, TestNode peer) =>
        (await PeerOf(node, peer))?.GetProperty("status").GetString();

    /// <summary>Moves the shared clock in small steps, letting background loops run between them.</summary>
    private async Task Advance(TimeSpan total, int stepMs = 50)
    {
        for (var moved = TimeSpan.Zero; moved < total; moved += TimeSpan.FromMilliseconds(stepMs))
        {
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            await Task.Delay(2);
        }
    }

    // L2-012 AC4
    [Fact]
    public void Clock_skew_recovery_restores_only_the_peer_with_an_accepted_datagram()
    {
        var services = Node("observer").Services;
        var peers = services.GetRequiredService<PeerTable>();
        var diagnostics = services.GetRequiredService<FactoryDiagnostics>();
        var guard = new ReplayGuard(_time);
        peers.Skewed = () => guard.SkewedPeers;
        var now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        long Stamp(int seconds) => HybridTimestamp.Pack(now + seconds * 1000, 0);
        string Reason(Guid id) => diagnostics.Computers().Single(c => c.Id == id).Reason();

        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        foreach (var (id, port) in new[] { (first, 47701), (second, 47702) })
        {
            var endpoint = new IPEndPoint(IPAddress.Loopback, port);
            Assert.Null(guard.Check(id, 1, Stamp(0)));
            peers.Seen(id, endpoint, new Announce("worker", 1, endpoint, ["agent:codex"], 1, 1, true, [], []));
            Assert.Equal("ready", Reason(id));
            Assert.Equal(RejectionReasons.ClockSkew, guard.Check(id, 2, Stamp(121)));
            Assert.Equal("clock-skew", Reason(id));
        }

        Assert.Equal(RejectionReasons.Replay, guard.Check(first, 1, Stamp(0)));
        Assert.Equal("clock-skew", Reason(first));

        Assert.Null(guard.Check(first, 3, Stamp(120)));
        Assert.Equal("ready", Reason(first));
        Assert.Equal("clock-skew", Reason(second));
    }

    // L2-008 AC1: two members on the same network list each other as online within 5 s.
    [Fact]
    public async Task Two_members_find_each_other_within_five_seconds()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);

        await Advance(TimeSpan.FromSeconds(5));

        var seenByA = await PeerOf(a, b);
        Assert.NotNull(seenByA);
        Assert.Equal("online", seenByA.Value.GetProperty("status").GetString());
        Assert.Equal(Environment.MachineName, seenByA.Value.GetProperty("name").GetString());
        Assert.Equal(1, seenByA.Value.GetProperty("totalSlots").GetInt32());
        Assert.Equal("online", await StatusOf(b, a));
        Assert.DoesNotContain(await Peers(a), p => p.GetProperty("nodeId").GetGuid() == IdOf(a)); // never itself
    }

    // L2-008 AC5
    [Fact]
    public async Task One_way_multicast_keeps_both_peers_visible_without_a_reply_loop()
    {
        _network.DropMulticastWhen = (from, to) => from == "b" && to == "a";
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        for (var i = 0; i < 5; i++)
        {
            await Advance(TimeSpan.FromSeconds(5));
            Assert.Equal("online", await StatusOf(a, b));
            Assert.Equal("online", await StatusOf(b, a));
        }

        _network.DropMulticastWhen = (_, _) => true;
        await Advance(TimeSpan.FromSeconds(16));
        Assert.Equal("offline", await StatusOf(a, b));
        Assert.Equal("offline", await StatusOf(b, a));
    }

    // L2-008 AC5
    [Fact]
    public async Task Direct_announcements_stop_once_both_multicast_paths_work()
    {
        var codec = new EnvelopeCodec(MeshKey.Derive(Studio.Secret));
        var replies = 0;
        _network.ObserveUnicast = data =>
        {
            if (codec.Open(data.Span).Message is Announce) Interlocked.Increment(ref replies);
        };
        _network.DropMulticastWhen = (from, _) => from == "b";
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await Advance(TimeSpan.FromSeconds(5));
        Assert.True(Volatile.Read(ref replies) > 0);
        _network.DropMulticastWhen = null;
        await Advance(TimeSpan.FromSeconds(6));
        Interlocked.Exchange(ref replies, 0);
        await Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(0, Volatile.Read(ref replies));
        Assert.Equal("online", await StatusOf(a, b));
        Assert.Equal("online", await StatusOf(b, a));
    }

    // L2-008 AC2: a node sends between 8 and 12 announcements in 20 s.
    [Fact]
    public async Task A_node_announces_every_two_seconds_with_jitter()
    {
        var sniffer = _network.Join("sniffer");
        var a = Node("a");
        var captured = new List<Tutti.Node.Seams.ReceivedDatagram>();
        using var stop = new CancellationTokenSource();
        var capture = Task.Run(async () =>
        {
            try { await foreach (var d in sniffer.ReceiveAllAsync(stop.Token)) lock (captured) captured.Add(d); }
            catch (OperationCanceledException) { }
        });

        a.JoinFactory(Studio);
        await Advance(TimeSpan.FromSeconds(20));
        stop.Cancel();
        await capture;

        var codec = new EnvelopeCodec(MeshKey.Derive(Studio.Secret));
        int announces;
        lock (captured) announces = captured.Count(d => codec.Open(d.Payload.Span).Message is Announce);
        Assert.InRange(announces, 8, 12);
    }

    // L2-008 AC3: a node from another factory is ignored and not listed.
    [Fact]
    public async Task A_node_from_another_factory_is_not_listed()
    {
        var a = Node("a", Studio);
        Node("c", new FactoryMembership(Guid.NewGuid(), "Elsewhere", RandomNumberGenerator.GetBytes(32)));

        await Advance(TimeSpan.FromSeconds(5));

        Assert.Empty(await Peers(a));
        Assert.True(a.Services.GetRequiredService<MeshMetrics>().RejectedCount(RejectionReasons.AuthFailed) > 0);
    }

    // L2-008 AC4: a change in free slots goes out with the next announcement and peers show it within 3 s.
    [Fact]
    public async Task A_change_in_free_slots_reaches_peers_within_three_seconds()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        var release = new TaskCompletionSource();
        a.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            await release.Task.WaitAsync(ct);
            return (["done"], new Tutti.Node.Seams.AgentRunResult(0, false));
        };
        await a.InstallFakeAgentAsync();
        await Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(1, (await PeerOf(b, a))!.Value.GetProperty("freeSlots").GetInt32());

        var client = await a.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true }); // the owner's consent (L2-049)
        var submitted = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "implement", ["title"] = "Busy", ["prompt"] = "Work" });
        var jobId = (await submitted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => a.Services.GetRequiredService<Tutti.Node.Worker.JobWorker>().RunningCount == 1, _time);

        await Advance(TimeSpan.FromSeconds(3));
        var seen = (await PeerOf(b, a))!.Value;
        Assert.Equal(0, seen.GetProperty("freeSlots").GetInt32());
        Assert.Equal([jobId], seen.GetProperty("runningJobs").EnumerateArray().Select(j => j.GetGuid()));
        release.SetResult();
    }

    // L2-009 AC1, AC3: a peer that stops sending is suspect after 7 s and offline after 15 s, on the injected clock.
    [Fact]
    public async Task A_silent_peer_becomes_suspect_then_offline_and_each_change_is_published()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await Advance(TimeSpan.FromSeconds(3));
        Assert.Equal("online", await StatusOf(b, a));
        var published = b.Services.GetRequiredService<FakeRealtimeNotifier>().Published;
        published.Clear();

        _network.Partition(["a"], ["b"]);
        await Advance(TimeSpan.FromSeconds(6));
        Assert.Equal("online", await StatusOf(b, a));
        await Advance(TimeSpan.FromSeconds(2.5));
        Assert.Equal("suspect", await StatusOf(b, a));
        Assert.Contains(published, s => s.Contains("peers"));
        published.Clear();

        await Advance(TimeSpan.FromSeconds(7));
        Assert.Equal("offline", await StatusOf(b, a));
        Assert.Contains(published, s => s.Contains("peers"));
    }

    // L2-009 AC2: one valid Announce brings an offline peer back online within 100 ms.
    [Fact]
    public async Task One_announce_brings_an_offline_peer_back_online_at_once()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await Advance(TimeSpan.FromSeconds(3));
        _network.Partition(["a"], ["b"]);
        await Advance(TimeSpan.FromSeconds(16));
        Assert.Equal("offline", await StatusOf(b, a));

        _network.Heal();
        for (var i = 0; i < 60; i++)
        {
            var before = _network.DeliveredTo("b");
            _time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Delay(2);
            if (_network.DeliveredTo("b") == before) continue;
            // An announcement arrived in this step: without moving the clock again, A must be online.
            await TestNode.Eventually(() => StatusOf(b, a).Result == "online", timeoutMs: 2000);
            return;
        }
        Assert.Fail("No announcement arrived after the network healed.");
    }

    // L2-009: a Leave makes the peer offline at once.
    [Fact]
    public async Task A_leave_makes_the_peer_offline_at_once()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await Advance(TimeSpan.FromSeconds(3));

        a.Services.GetRequiredService<CurrentFactory>().Clear();

        await TestNode.Eventually(() => StatusOf(b, a).Result == "offline", timeoutMs: 2000);
        Assert.Empty(await Peers(a));
    }

    // L2-102, L2-103. Authenticated traffic in one direction is distinct from a group receipt.
    [Fact]
    public async Task Path_report_and_bounded_recovery_follow_the_link()
    {
        _network.DropMulticastWhen = (from, to) => from == "b" && to == "a";
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        using var client = await a.CreateSessionClientAsync();
        await Advance(TimeSpan.FromSeconds(6));
        var report = await client.GetFromJsonAsync<JsonObject>("/api/diagnostics");
        Assert.Equal("direct-only", report!["computers"]![1]!["path"]!["reason"]!.GetValue<string>());
        _network.DropWhen = (_, _) => true;
        await Advance(TimeSpan.FromSeconds(90), 250);
        var monitor = a.Services.GetRequiredService<NetworkChangeMonitor>();
        Assert.Equal(3, monitor.Attempts);
        Assert.True(monitor.NextAttempt > _time.GetUtcNow());
        _network.DropWhen = null;
        _network.DropMulticastWhen = null;
        await Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(0, monitor.Attempts);
        Assert.Equal("online", await StatusOf(a, b));
        Assert.Contains("recovered", await client.GetStringAsync("/api/diagnostics/export"));
    }

    // L2-009 AC4–5, L2-103 AC4. Only one peer loses discovery. Its ledger still advances.
    [Fact]
    public async Task A_running_peer_stays_visible_and_recovery_runs_while_another_peer_is_online()
    {
        var a = Node("observer", Studio);
        var b = Node("worker", Studio);
        var c = Node("healthy", Studio);
        using var client = await a.CreateSessionClientAsync();
        await Advance(TimeSpan.FromSeconds(5));
        _network.Partition(["observer", "healthy"], ["worker"]);
        await Advance(TimeSpan.FromSeconds(20));
        Assert.Equal("offline", await StatusOf(a, b));
        Assert.Equal("online", await StatusOf(a, c));
        var monitor = a.Services.GetRequiredService<NetworkChangeMonitor>();
        Assert.Equal(0, monitor.Attempts);
        var table = a.Services.GetRequiredService<PeerTable>();
        var ledger = a.Services.GetRequiredService<LedgerStore>();
        var published = a.Services.GetRequiredService<FakeRealtimeNotifier>().Published;
        var worker = IdOf(b);
        var id = Guid.NewGuid();
        var stamp = HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0);
        published.Clear();
        ledger.AppendAll([
            new JobCreated { JobId = id, Origin = worker, Sequence = 1, Timestamp = stamp - 2 },
            new JobClaimed { JobId = id, Origin = worker, Sequence = 2, Timestamp = stamp - 1, Node = worker },
            new JobHeartbeat { JobId = id, Origin = worker, Sequence = 3, Timestamp = stamp, Node = worker }
        ]);
        var peer = (await PeerOf(a, b))!.Value;
        Assert.Equal("online", peer.GetProperty("status").GetString());
        Assert.Equal(id, peer.GetProperty("runningJobs")[0].GetGuid());
        Assert.False(peer.GetProperty("accepting").GetBoolean());
        Assert.Contains(published, scopes => scopes.Contains("peers"));
        Assert.Equal(PeerStatus.Offline, table.Snapshot().Single(p => p.NodeId == worker).Status);
        var report = await client.GetFromJsonAsync<JsonObject>("/api/diagnostics");
        Assert.Contains(report!["computers"]!.AsArray(), p => p!["id"]!.GetValue<Guid>() == worker && p["status"]!.GetValue<string>() == "online");
        await Advance(TimeSpan.FromSeconds(6));
        Assert.Equal(1, monitor.Attempts);
        await Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("suspect", await StatusOf(a, b));
        await Advance(TimeSpan.FromSeconds(8));
        Assert.Equal("offline", await StatusOf(a, b));
        Assert.Equal(HybridTimestamp.ToDateTime(stamp), (await PeerOf(a, b))!.Value.GetProperty("lastSeen").GetDateTimeOffset());
        ledger.Append(new JobHeartbeat { JobId = id, Origin = worker, Sequence = 4, Timestamp = stamp + 1, Node = worker });
        Assert.Equal("offline", await StatusOf(a, b));
        var fresh = HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0);
        ledger.Append(new JobHeartbeat { JobId = id, Origin = worker, Sequence = 5, Timestamp = fresh, Node = worker });
        Assert.Equal("online", await StatusOf(a, b));
        table.Left(worker);
        ledger.Append(new JobHeartbeat { JobId = id, Origin = worker, Sequence = 6, Timestamp = fresh + 1, Node = worker });
        Assert.Equal("offline", await StatusOf(a, b));
        _network.Heal();
        await Advance(TimeSpan.FromSeconds(6));
        Assert.Equal("online", await StatusOf(a, b));
        Assert.Equal(0, monitor.Attempts);
    }

    // L2-009 AC5. A late update cannot restore a completed job or a departed membership.
    [Fact]
    public void Heartbeat_evidence_is_scoped_to_the_current_run_and_membership()
    {
        var events = new FakeRealtimeNotifier();
        var table = new PeerTable(_time, events);
        var endpoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 47701);
        var worker = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var announce = new Announce("worker", 1, endpoint, [], 2, 1, true, [first], []);
        table.Seen(worker, endpoint, announce);
        _time.Advance(TimeSpan.FromSeconds(8));
        table.Evaluate();
        var run = new JobState { JobId = first, Node = worker, Status = JobStatus.Running, LastHeartbeatAt = _time.GetUtcNow() };
        table.ObserveRun(run);
        table.ObserveRun(run with { JobId = second });
        Assert.Equal(2, table.DisplaySnapshot().Single().RunningJobs.Count);
        table.ObserveRun(run with { Status = JobStatus.Succeeded });
        Assert.Equal([second], table.DisplaySnapshot().Single().RunningJobs);
        table.ObserveRun(run with { JobId = second, Node = Guid.NewGuid() });
        Assert.Empty(table.DisplaySnapshot().Single().RunningJobs);
        Assert.Equal(PeerStatus.Suspect, table.DisplaySnapshot().Single().Status);
        table.ObserveRun(run);
        table.Clear();
        table.ObserveRun(run);
        Assert.Empty(table.DisplaySnapshot());
        table.Seen(worker, endpoint, announce with { RunningJobs = [] });
        Assert.Empty(table.DisplaySnapshot().Single().RunningJobs);
    }

    // L2-039 AC6 (issue 086): CPU sampling on /api/node and CPU + RTT latency in Announce / GET /api/peers.
    [Fact]
    public async Task Cpu_and_round_trip_latency_reach_peers_and_self_node_reports_cpu()
    {
        _network.Latency = TimeSpan.FromMilliseconds(10);
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        a.Services.GetRequiredService<FakeCpuSampler>().Percent = 69;
        b.Services.GetRequiredService<FakeCpuSampler>().Percent = 86;

        var self = await a.CreateClient().GetFromJsonAsync<JsonElement>("/api/node");
        Assert.Equal(69, self.GetProperty("cpu").GetInt32());

        await Advance(TimeSpan.FromSeconds(6), stepMs: 10);

        var seenByA = await PeerOf(a, b);
        Assert.NotNull(seenByA);
        Assert.Equal(86, seenByA.Value.GetProperty("cpu").GetInt32());
        Assert.InRange(seenByA.Value.GetProperty("latencyMs").GetInt32(), 15, 25);

        var seenByB = await PeerOf(b, a);
        Assert.NotNull(seenByB);
        Assert.Equal(69, seenByB.Value.GetProperty("cpu").GetInt32());
        Assert.InRange(seenByB.Value.GetProperty("latencyMs").GetInt32(), 15, 25);
    }
}
