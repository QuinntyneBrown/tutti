// Traces to: L2-025 AC1-AC6 (lease and job heartbeat)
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
    private async Task<(TestNode A, TestNode B, TestNode C, TaskCompletionSource Stopped)> FactoryAsync()
    {
        var nodes = new[] { "a", "b", "c" }.Select(name =>
        {
            var node = new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio);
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
    [Fact]
    public async Task A_job_on_its_last_attempt_fails_when_its_lease_expires()
    {
        var (a, b, c, _) = await FactoryAsync();
        var id = await RunOnBThenCutItOff(a, b, maxAttempts: 1);

        await Drive(() => JobOn(a, id)?.Status == JobStatus.Failed && JobOn(c, id)?.Status == JobStatus.Failed);

        Assert.Equal("Lease expired - node Kofi's ThinkPad stopped responding", JobOn(a, id)!.Result?.Summary);
        Assert.Empty(EventsOn(a, id).OfType<JobRequeued>());
        Assert.Single(EventsOn(a, id).OfType<JobCompleted>());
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
        await Drive(() => JobOn(observer, id)?.Status == JobStatus.Queued);
        Assert.Single(EventsOn(observer, id).OfType<JobRequeued>());
    }
}
