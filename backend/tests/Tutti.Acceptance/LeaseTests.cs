// Traces to: L2-025 AC1-AC13 (lease and job heartbeat)
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Scheduling;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class LeaseTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public LeaseTests() => _network = new SimulatedNetwork(_time, seed: 56);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 50, int maxMs = 120_000)
    {
        var moved = 0;
        while (!task.IsCompleted)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 120 s of node time.");
        }
        return await task;
    }

    private Task Drive(Func<bool> condition) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }));

    private async Task Settle(int ms)
    {
        for (var moved = 0; moved < ms; moved += 50)
        {
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(50));
        }
    }

    /// <summary>Members a, b and c that see each other; b runs jobs until they are cancelled, and records whether it was stopped.</summary>
    private async Task<(TestNode A, TestNode B, TestNode C, TaskCompletionSource Stopped)> FactoryAsync(string? timeout = "20")
    {
        var nodes = new[] { "a", "b", "c" }.Select(name =>
        {
            var node = new TestNode();
            if (timeout != null) node.WithSetting("Tutti:Lease:TimeoutSeconds", timeout);
            node.OnNetwork(_network, _time, name).JoinFactory(Studio);
            _nodes.Add(node);
            return node;
        }).ToArray();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        foreach (var node in nodes)
        {
            await node.InstallFakeAgentAsync();
            var self = node;
            node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
            {
                try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) { if (self == nodes[1]) stopped.TrySetResult(); throw; }
                return (["done"], new AgentRunResult(0, false));
            };
        }
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 2));
        return (nodes[0], nodes[1], nodes[2], stopped);
    }

    private static async Task SetAsync(TestNode node, JsonObject settings) =>
        (await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", settings)).EnsureSuccessStatusCode();

    private static async Task<Guid> SubmitAsync(TestNode node, int maxAttempts = 3)
    {
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Long run", ["prompt"] = $"Run {Guid.NewGuid()}", ["maxAttempts"] = maxAttempts,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<LocalLedger>().NodeId;
    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);
    private static IReadOnlyList<LedgerEvent> EventsOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().EventsFor(id);

    /// <summary>b claims a job and runs it, heartbeating; then b is cut off from a and c.</summary>
    private async Task<Guid> RunOnBThenCutItOff(TestNode a, TestNode b, int maxAttempts = 3)
    {
        await SetAsync(b, new JsonObject { ["accepting"] = true, ["name"] = "Kofi's ThinkPad" });
        var id = await SubmitAsync(a, maxAttempts);
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Running && JobOn(a, id)?.Node == IdOf(b));
        await Settle(12_000);
        Assert.True(EventsOn(a, id).OfType<JobHeartbeat>().Count(h => h.Node == IdOf(b)) >= 2, "b heartbeats every 5 s");
        Assert.Equal(JobStatus.Running, JobOn(a, id)!.Status);
        _network.Partition(["a", "c"], ["b"]);
        return id;
    }

    // L2-025 AC12. A partition alone must never spend an attempt by default.
    [Theory]
    [InlineData(null, 3)]
    [InlineData(null, 1)]
    [InlineData("0", 1)]
    [InlineData("-1", 3)]
    [InlineData("oops", 3)]
    public async Task Disabled_expiry_keeps_the_job_running(string? timeout, int attempts)
    {
        var (a, b, c, _) = await FactoryAsync(timeout);
        var id = await RunOnBThenCutItOff(a, b, attempts);
        await Settle(35_000);
        foreach (var observer in new[] { a, c })
        {
            Assert.Equal(JobStatus.Running, JobOn(observer, id)!.Status);
            Assert.Equal(0, JobOn(observer, id)!.AttemptCount);
            Assert.DoesNotContain(EventsOn(observer, id), e => e is JobRequeued or JobCompleted);
        }
    }

    // L2-025 AC13. A longer timeout leaves work alone beyond the old 20 seconds.
    [Fact]
    public async Task Recovery_waits_for_the_configured_silence_interval()
    {
        var (a, b, c, _) = await FactoryAsync("45");
        var id = await RunOnBThenCutItOff(a, b);
        await Settle(35_000);
        Assert.Equal(JobStatus.Running, JobOn(a, id)!.Status);
        await Settle(15_000);
        Assert.Equal(JobStatus.Queued, JobOn(c, id)!.Status);
        Assert.Single(EventsOn(c, id).OfType<JobRequeued>());
    }

    // L2-025 AC1 and AC3: a job on a node that stops responding is requeued once with its attempt counted, and another node claims it.
    [Fact]
    public async Task A_job_on_a_vanished_node_is_requeued_once_and_claimed_elsewhere()
    {
        var (a, b, c, _) = await FactoryAsync();
        var id = await RunOnBThenCutItOff(a, b);
        var cut = _time.GetUtcNow();

        await Drive(() => JobOn(a, id)?.Status == JobStatus.Queued && JobOn(c, id)?.Status == JobStatus.Queued);
        Assert.InRange((_time.GetUtcNow() - cut).TotalSeconds, 10, 30);
        Assert.Equal(1, JobOn(a, id)!.AttemptCount);
        Assert.Equal("lease-expired", JobOn(a, id)!.Reason);

        await SetAsync(c, new JsonObject { ["accepting"] = true });
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Running && JobOn(a, id)?.Node == IdOf(c));
        await Settle(5_000);
        Assert.Single(EventsOn(a, id).OfType<JobRequeued>());
        Assert.Single(EventsOn(c, id).OfType<JobRequeued>());
    }

    // L2-025 AC2: on its last attempt the job fails, naming the node that stopped responding.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_job_on_its_last_attempt_fails_when_its_lease_expires(bool incompatible)
    {
        var (a, b, c, _) = await FactoryAsync();
        var id = await RunOnBThenCutItOff(a, b, maxAttempts: 1);
        var observer = IdOf(a).CompareTo(IdOf(c)) < 0 ? a : c;
        if (incompatible)
        {
            // AC8: a rejected datagram updates LastSeen without an authenticated announcement.
            var peers = observer.Services.GetRequiredService<PeerTable>();
            peers.Left(IdOf(b));
            peers.Incompatible(IdOf(b), new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 47701), 99);
        }

        await Drive(() => JobOn(a, id)?.Status == JobStatus.Failed && JobOn(c, id)?.Status == JobStatus.Failed);

        Assert.Equal("Lease expired - node Kofi's ThinkPad stopped responding", JobOn(a, id)!.Result?.Summary);
        Assert.Empty(EventsOn(a, id).OfType<JobRequeued>());
        Assert.Single(EventsOn(a, id).OfType<JobCompleted>());
        var prefix = $"Warning: Job {id}: lease of {IdOf(b)} expired; failed";
        await Drive(() => observer.Logs.Messages.Any(m => m.StartsWith(prefix)));
        var warning = Assert.Single(observer.Logs.Messages, m => m.StartsWith(prefix));
        Assert.Contains("heartbeatAgeMs=", warning);
        if (incompatible) Assert.Contains("announcementAgeMs=(null) listsJob=(null)", warning);
    }

    // L2-025 AC7: prove a post-expiry heartbeat actually crosses the healed partition.
    [Fact]
    public async Task Late_heartbeat_after_final_lease_expiry_does_not_reopen_the_job()
    {
        var (a, b, c, stopped) = await FactoryAsync();
        var id = await RunOnBThenCutItOff(a, b, maxAttempts: 1);
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Failed && JobOn(c, id)?.Status == JobStatus.Failed);
        var expiry = Assert.Single(EventsOn(a, id).OfType<JobCompleted>());
        var failed = JobOn(a, id)!;
        Assert.Equal("Lease expired - node Kofi's ThinkPad stopped responding", failed.Result?.Summary);

        await Drive(() => EventsOn(b, id).OfType<JobHeartbeat>().Any(h => h.Timestamp > expiry.Timestamp));
        var late = EventsOn(b, id).OfType<JobHeartbeat>().First(h => h.Timestamp > expiry.Timestamp);
        Assert.Equal(IdOf(b), late.Origin);
        Assert.DoesNotContain(late, EventsOn(a, id));

        _network.Heal();
        await Drive(() => EventsOn(a, id).Contains(late) && EventsOn(c, id).Contains(late)
            && EventsOn(b, id).OfType<JobCompleted>().Any(e => e.Timestamp == expiry.Timestamp));

        foreach (var node in new[] { a, b, c })
        {
            var job = JobOn(node, id)!;
            Assert.Equal(JobStatus.Failed, job.Status);
            Assert.Equal(1, job.AttemptCount);
            Assert.Equal(failed.CompletedAt, job.CompletedAt);
            Assert.Equal(failed.Result?.Summary, job.Result?.Summary);
            Assert.Equal(expiry.Timestamp, job.UpdatedTimestamp);
            Assert.True(job.LastHeartbeatAt <= job.CompletedAt);
            Assert.Single(EventsOn(node, id).OfType<JobCompleted>());
            Assert.Empty(EventsOn(node, id).OfType<JobRequeued>());
        }
        await Drive(() => stopped.Task.IsCompleted);
    }

    // L2-025 AC4: the cut-off node learns its run was requeued, stops its agent within 5 s and throws away its result.
    [Fact]
    public async Task A_node_that_returns_stops_its_superseded_run_and_drops_its_result()
    {
        var (a, b, c, stopped) = await FactoryAsync();
        var id = await RunOnBThenCutItOff(a, b);
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Queued);
        Assert.Equal(JobStatus.Running, JobOn(b, id)!.Status); // b has not heard
        Assert.False(stopped.Task.IsCompleted);

        _network.Heal();
        await Drive(() => JobOn(b, id)?.Status == JobStatus.Queued || JobOn(b, id)?.AttemptCount == 1);
        var learned = _time.GetUtcNow();
        // The superseded run has stopped. (b, the only accepting node, may then claim the requeued job afresh: that is a
        // new attempt, not the old run.)
        await Drive(() => stopped.Task.IsCompleted && b.Logs.Messages.Any(m => m.Contains($"Job {id}: stopped")));
        Assert.True(_time.GetUtcNow() - learned <= TimeSpan.FromSeconds(5), $"took {(_time.GetUtcNow() - learned).TotalMilliseconds} ms of node time");

        await Settle(3_000);
        Assert.DoesNotContain(EventsOn(a, id), e => e.Origin == IdOf(b) && e is JobCompleted or JobCancelled or JobRequeued);
        Assert.DoesNotContain(EventsOn(b, id), e => e.Origin == IdOf(b) && e is JobCompleted or JobCancelled or JobRequeued);
    }

    // L2-025 AC5: even the lowest-ID observer must not take over when it loses both peers.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Isolated_observer_cannot_end_a_healthy_run(int attempts)
    {
        var (a, b, c, stopped) = await FactoryAsync();
        await SetAsync(b, new JsonObject { ["accepting"] = true });
        var id = await SubmitAsync(a, attempts);
        await Drive(() => new[] { a, b, c }.All(n => JobOn(n, id)?.StartedAt != null));
        _network.Partition(["a"], ["b", "c"]);
        // Rejoining the mesh clears the peer table. An empty table must not
        // give this observer permission to expire every other node's work.
        if (attempts == 1) a.Services.GetRequiredService<PeerTable>().Clear();
        await Settle(32_000);
        Assert.Equal(JobStatus.Running, JobOn(a, id)!.Status);
        _network.Heal();
        await Settle(15_000);
        foreach (var node in new[] { a, b, c })
        {
            Assert.Equal(IdOf(b), JobOn(node, id)!.Node);
            Assert.Equal(0, JobOn(node, id)!.AttemptCount);
            Assert.DoesNotContain(EventsOn(node, id), e => e is JobRequeued or JobCompleted);
        }
        Assert.False(stopped.Task.IsCompleted);
    }

    // L2-025 AC10: one worker, two stale ledger streams, only one job still announced.
    [Fact]
    public async Task An_announcement_renews_only_the_listed_job_on_a_shared_worker()
    {
        var (a, b, c, _) = await FactoryAsync();
        await SetAsync(b, new JsonObject { ["accepting"] = true, ["slots"] = 2 });
        var listed = await SubmitAsync(a);
        var omitted = await SubmitAsync(a);
        var observers = new[] { a, c };
        var worker = IdOf(b);
        await Drive(() => observers.All(n => new[] { listed, omitted }.All(id =>
            JobOn(n, id)?.Node == worker && EventsOn(n, id).OfType<JobHeartbeat>().Any())));

        _network.Partition(["a", "c"], ["b"]);
        var endpoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 47701);
        var announcement = new Tutti.Node.Mesh.Announce("b", 1, endpoint, [], 2, 1, true, [listed], []);
        for (var i = 0; i < 8; i++)
        {
            foreach (var observer in observers)
                observer.Services.GetRequiredService<PeerTable>().Seen(worker, endpoint, announcement);
            await Settle(4_000);
        }

        foreach (var observer in observers)
        {
            var active = JobOn(observer, listed)!;
            Assert.Equal(JobStatus.Running, active.Status);
            Assert.Equal(worker, active.Node);
            Assert.Equal(0, active.AttemptCount);
            Assert.Empty(EventsOn(observer, listed).OfType<JobRequeued>());

            var recovered = JobOn(observer, omitted)!;
            Assert.Equal(JobStatus.Queued, recovered.Status);
            Assert.Equal("lease-expired", recovered.Reason);
            Assert.Equal(1, recovered.AttemptCount);
            Assert.Single(EventsOn(observer, omitted).OfType<JobRequeued>());
        }
    }

    // L2-025 AC6: the ledger stalls but the worker still announces this exact job.
    [Fact]
    public async Task Fresh_job_announcements_protect_a_run_until_they_also_stop()
    {
        var (a, b, c, _) = await FactoryAsync();
        var id = await RunOnBThenCutItOff(a, b);
        var observer = IdOf(a).CompareTo(IdOf(c)) < 0 ? a : c;
        var peers = observer.Services.GetRequiredService<PeerTable>();
        var endpoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 47701);
        for (var i = 0; i < 8; i++)
        {
            peers.Seen(IdOf(b), endpoint, new Tutti.Node.Mesh.Announce("b", 1, endpoint, [], 1, 0, true, [id], []));
            await Settle(4_000);
        }
        Assert.Equal(JobStatus.Running, JobOn(observer, id)!.Status);
        var beat = JobOn(observer, id)!.LastHeartbeatAt!.Value;
        var announced = peers.Snapshot().Single(p => p.NodeId == IdOf(b)).LastSeen;
        await Drive(() => JobOn(observer, id)?.Status == JobStatus.Queued);
        Assert.Single(EventsOn(observer, id).OfType<JobRequeued>());

        // AC8: the last announcement arrived well after the ledger stalled.
        var prefix = $"Warning: Job {id}: lease of {IdOf(b)} expired; requeued";
        await Drive(() => observer.Logs.Messages.Any(m => m.StartsWith(prefix)));
        var warning = Assert.Single(observer.Logs.Messages, m => m.StartsWith(prefix));
        var ages = System.Text.RegularExpressions.Regex.Match(warning,
            @"heartbeatAgeMs=(\d+) announcementAgeMs=(\d+) listsJob=True");
        Assert.True(ages.Success, warning);
        var heartbeatMs = long.Parse(ages.Groups[1].Value);
        var announcementMs = long.Parse(ages.Groups[2].Value);
        Assert.True(announcementMs > 20_000);
        Assert.Equal((long)(announced - beat).TotalMilliseconds, heartbeatMs - announcementMs);
    }

    // L2-025 AC9: the second interruption is entirely between monitor samples.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Second_disconnect_restarts_lease_catch_up(bool deliveryFailed)
    {
        var (a, b, c, _) = await FactoryAsync();
        var id = await RunOnBThenCutItOff(a, b);
        var (observer, witness) = IdOf(a).CompareTo(IdOf(c)) < 0 ? (a, c) : (c, a);
        var services = observer.Services;

        // Freeze the network and drive only this observer's presence and lease checks.
        var clock = new FakeTimeProvider(_time.GetUtcNow() + TimeSpan.FromSeconds(21));
        var peers = new PeerTable(clock, new FakeRealtimeNotifier());
        using var monitor = new LeaseMonitor(services.GetRequiredService<LedgerStore>(),
            services.GetRequiredService<LocalLedger>(), services.GetRequiredService<JobQueries>(),
            peers, services.GetRequiredService<CurrentFactory>(), clock,
            services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(),
            services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<LeaseMonitor>>());
        var endpoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 47701);
        void Announce(TestNode peer) => peers.Seen(IdOf(peer), endpoint,
            new Tutti.Node.Mesh.Announce("peer", 1, endpoint, [], 1, 0, true, [], []));

        Announce(b);
        peers.Left(IdOf(b));
        Announce(witness);
        peers.Left(IdOf(witness));
        monitor.Check();
        Announce(witness);
        monitor.Check();
        clock.Advance(TimeSpan.FromSeconds(4));
        if (deliveryFailed) peers.Unreachable(IdOf(witness));
        else peers.Left(IdOf(witness));
        Announce(witness);
        monitor.Check();

        clock.Advance(TimeSpan.FromSeconds(4));
        Announce(witness); // normal refresh must preserve continuous contact
        monitor.Check();
        Assert.Equal(JobStatus.Running, JobOn(observer, id)!.Status);
        Assert.Empty(EventsOn(observer, id).OfType<JobRequeued>());

        clock.Advance(TimeSpan.FromSeconds(1));
        monitor.Check();
        Assert.Equal(JobStatus.Queued, JobOn(observer, id)!.Status);
        Assert.Equal(1, JobOn(observer, id)!.AttemptCount);
        Assert.Single(EventsOn(observer, id).OfType<JobRequeued>());
    }

    // L2-025 AC11: replication can fill a sequence gap after success is already visible.
    [Fact]
    public async Task Delayed_heartbeats_preserve_success_on_the_receiving_peer()
    {
        await using var node = new TestNode();
        _ = node.Server;
        var gate = node.Services.GetRequiredService<RemoteEventGate>();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var job = Guid.NewGuid();
        var sender = Guid.NewGuid();
        var worker = Guid.NewGuid();
        static string Snapshot(JobState? state) => JsonSerializer.Serialize(state, LedgerJson.Options);
        static long Stamp(int seconds) => HybridTimestamp.Pack(1_700_000_000_000L + seconds * 1000, 0);
        AdmitResult Receive(params LedgerEvent[] events) => gate.Admit(LedgerBatch.Parse(LedgerBatch.ToBytes(events))!);

        var missing = new JobHeartbeat { JobId = job, Origin = worker, Sequence = 3, Timestamp = Stamp(7), Node = worker };
        Assert.Equal(new AdmitResult(4, 0), Receive(
            new JobCreated { JobId = job, Origin = sender, Sequence = 1, Timestamp = Stamp(0), Draft = new() { Title = "Add login", Prompt = "Add a login page" } },
            new JobClaimed { JobId = job, Origin = worker, Sequence = 1, Timestamp = Stamp(1), Node = worker },
            new JobStarted { JobId = job, Origin = worker, Sequence = 2, Timestamp = Stamp(2), Node = worker },
            new JobCompleted { JobId = job, Origin = worker, Sequence = 4, Timestamp = Stamp(10), Node = worker,
                Outcome = JobOutcome.Succeeded, Summary = "done", ExitCode = 0 }));
        var completed = ledger.GetJob(job)!;
        Assert.Equal(JobStatus.Succeeded, completed.Status);
        Assert.Equal("done", completed.Result?.Summary);

        Assert.Equal(new AdmitResult(1, 0), Receive(missing));
        var expected = completed with { LastHeartbeatAt = HybridTimestamp.ToDateTime(missing.Timestamp) };
        Assert.Equal(Snapshot(expected), Snapshot(ledger.GetJob(job)));

        var late = missing with { Sequence = 5, Timestamp = Stamp(12) };
        Assert.Equal(new AdmitResult(1, 0), Receive(late, missing));
        Assert.Equal(Snapshot(expected), Snapshot(ledger.GetJob(job)));
        Assert.Equal(new long[] { 3, 5 }, ledger.EventsFor(job).OfType<JobHeartbeat>().Select(h => h.Sequence).Order());
    }
}
