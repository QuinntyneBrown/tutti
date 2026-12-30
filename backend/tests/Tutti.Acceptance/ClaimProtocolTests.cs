// Traces to: L2-023 AC1-AC3 (claim protocol), L2-024 AC2-AC3 (slots and consent across the mesh), L2-022 AC1 (only eligible nodes send intents)
using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Seams;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Observability;
using Tutti.Node.Presence;
using Tutti.Node.Worker;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class ClaimProtocolTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public ClaimProtocolTests() => _network = new SimulatedNetwork(_time, seed: 50);

    public async ValueTask DisposeAsync()
    {
        _release.TrySetResult();
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    /// <summary>Members that see each other online, each with an agent whose runs last until the test releases them.</summary>
    private async Task<TestNode[]> FactoryAsync(int count)
    {
        var nodes = Enumerable.Range(0, count).Select(i =>
        {
            var node = new TestNode().OnNetwork(_network, _time, $"n{i}").JoinFactory(Studio);
            _nodes.Add(node);
            return node;
        }).ToArray();
        foreach (var node in nodes)
        {
            await node.InstallFakeAgentAsync();
            node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
            {
                await _release.Task.WaitAsync(ct);
                return (["done"], new AgentRunResult(0, false));
            };
        }
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == count - 1));
        return nodes;
    }

    // L2-057 AC8
    [Fact]
    public async Task Real_work_does_not_spend_a_second_of_node_time()
    {
        var start = _time.GetUtcNow();
        await _time.DriveSettled(Task.Run(async () => { await Task.Delay(400); return true; }));
        Assert.True(_time.GetUtcNow() - start < TimeSpan.FromSeconds(1), (_time.GetUtcNow() - start).ToString());
    }

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 20, int maxMs = 30_000)
    {
        var moved = 0;
        while (!task.IsCompleted)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
        return await task;
    }

    private Task Drive(Func<bool> condition, int maxMs = 30_000) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }), maxMs: maxMs);

    /// <summary>Moves node time on with nothing to wait for, so that whatever would happen in it happens.</summary>
    private async Task Settle(int ms)
    {
        for (var moved = 0; moved < ms; moved += 20)
        {
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(20));
        }
    }

    private static async Task SetAsync(TestNode node, JsonObject settings) =>
        (await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", settings)).EnsureSuccessStatusCode();

    private static async Task<Guid> SubmitAsync(TestNode node, string title, string priority = "normal", string[]? requires = null)
    {
        var body = new JsonObject { ["title"] = title, ["prompt"] = $"{title} {Guid.NewGuid()}", ["priority"] = priority };
        if (requires is not null) body["requiredCapabilities"] = new JsonArray([.. requires.Select(r => (JsonNode)r)]);
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<LocalLedger>().NodeId;
    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);
    private static JobWorker Worker(TestNode node) => node.Services.GetRequiredService<JobWorker>();
    private static int Runs(TestNode node) => node.Services.GetRequiredService<FakeAgentRunner>().Runs.Count;

    private static IReadOnlyList<JobClaimIntent> IntentsOn(TestNode node, Guid id) =>
        node.Services.GetRequiredService<LedgerStore>().EventsFor(id).OfType<JobClaimIntent>().ToList();

    /// <summary>Waits until every node has the job, so scheduling starts from the same view.</summary>
    private Task Replicated(TestNode[] nodes, params Guid[] ids) =>
        Drive(() => nodes.All(n => ids.All(id => JobOn(n, id) is not null)));

    // L2-023 AC5: only a timer, not a new event, can free this handoff.
    [Fact]
    public async Task A_disappearing_claimant_does_not_strand_a_ready_successor()
    {
        var nodes = await FactoryAsync(3);
        using var drain = Worker(nodes[0]).Hold();
        var parent = await SubmitAsync(nodes[0], "Prepare");
        var ledger = nodes[0].Services.GetRequiredService<LocalLedger>();
        var child = Guid.NewGuid();
        ledger.Record(new JobCreated { JobId = child, Draft = new Tutti.Node.Jobs.JobDraft
            { Title = "Verify", Prompt = "Verify prepared output", DependsOn = [parent] } });
        await Replicated(nodes, child);
        Assert.Equal(JobStatus.Blocked, JobOn(nodes[2], child)!.Status);
        ledger.Record(new JobClaimed { JobId = parent, Node = ledger.NodeId });
        var ready = _time.GetUtcNow();
        ledger.Record(new JobCompleted { JobId = parent, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded });
        await Drive(() => nodes.All(n => JobOn(n, child)?.Status == JobStatus.Queued));
        nodes[1].Services.GetRequiredService<LocalLedger>().Record(new JobClaimIntent { JobId = child, Node = IdOf(nodes[1]) });
        await Drive(() => IntentsOn(nodes[2], child).Count == 1);
        await SetAsync(nodes[2], new JsonObject { ["accepting"] = true });
        await Settle(500);
        Assert.Equal(0, Runs(nodes[2]));
        await Settle(1300);
        Assert.Equal(1, Runs(nodes[2]));
        Assert.Equal(1, nodes.Sum(Runs));
        Assert.True(JobOn(nodes[2], child)!.StartedAt - ready <= TimeSpan.FromSeconds(2));
    }

    // L2-023 AC1: 5 eligible idle nodes and 1 queued job: exactly one node runs it, the others are idle again within 1 s.
    [Fact]
    public async Task One_job_and_five_eligible_nodes_runs_on_exactly_one_node()
    {
        var nodes = await FactoryAsync(5);
        var id = await SubmitAsync(nodes[0], "Only once");
        await Replicated(nodes, id);

        var start = _time.GetUtcNow();
        await Task.WhenAll(nodes.Select(n => SetAsync(n, new JsonObject { ["accepting"] = true })));
        await _time.DriveSettled(() => nodes.Sum(Runs) == 1 && nodes.Count(n => Worker(n).RunningCount == 1) == 1
            && nodes.All(n => Worker(n).ClaimingCount == 0));
        Assert.True(_time.GetUtcNow() - start < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - start).TotalMilliseconds} ms of node time");

        await Settle(2000);
        Assert.Equal(1, nodes.Sum(Runs));
        var runner = nodes.Single(n => Runs(n) == 1);
        Assert.All(nodes, n => Assert.Equal(IdOf(runner), JobOn(n, id)?.Node));
        Assert.All(nodes.Where(n => n != runner), n => Assert.Equal(0, Worker(n).RunningCount));
        // Every node that sent an intent and lost counted a claim conflict (L2-054).
        Assert.Contains(IntentsOn(runner, id), i => i.Node == IdOf(runner));
        var losers = IntentsOn(runner, id).Select(i => i.Node).Distinct().Where(n => n != IdOf(runner)).ToList();
        Assert.Equal(losers.Count, nodes.Where(n => n != runner).Sum(n => (int)n.Services.GetRequiredService<NodeMetrics>().ClaimConflicts));
    }

    // L2-023 AC2: 20 queued jobs and 4 nodes with 1 slot each: 4 jobs run within 2 s, each on a different node.
    [Fact]
    public async Task Twenty_jobs_on_four_single_slot_nodes_start_four_runs_on_different_nodes()
    {
        var nodes = await FactoryAsync(4);
        var ids = new List<Guid>();
        for (var i = 0; i < 20; i++) ids.Add(await SubmitAsync(nodes[0], $"Job {i}"));
        await Replicated(nodes, [.. ids]);

        var start = _time.GetUtcNow();
        await Task.WhenAll(nodes.Select(n => SetAsync(n, new JsonObject { ["accepting"] = true })));
        await _time.DriveSettled(() => nodes.All(n => Worker(n).RunningCount == 1));
        Assert.True(_time.GetUtcNow() - start < TimeSpan.FromSeconds(2), $"took {(_time.GetUtcNow() - start).TotalMilliseconds} ms of node time");

        await Drive(() => nodes.All(n => ids.Count(id => JobOn(n, id)?.Status == JobStatus.Running) == 4));
        var running = ids.Select(id => JobOn(nodes[0], id)!).Where(j => j.Status == JobStatus.Running).ToList();
        Assert.Equal(nodes.Select(IdOf).Order(), running.Select(j => j.Node!.Value).Order());
        await Settle(1000);
        Assert.Equal(4, nodes.Sum(Runs));
    }

    // L2-023 AC3: a high priority job is claimed before an older normal one, through the protocol.
    [Fact]
    public async Task A_high_priority_job_is_claimed_before_an_older_normal_one()
    {
        var nodes = await FactoryAsync(3);
        var older = await SubmitAsync(nodes[1], "Older normal");
        await Settle(100);
        var urgent = await SubmitAsync(nodes[2], "Newer high", priority: "high");
        await Replicated(nodes, older, urgent);

        await SetAsync(nodes[0], new JsonObject { ["accepting"] = true });
        await Drive(() => Worker(nodes[0]).RunningCount == 1);
        await Drive(() => JobOn(nodes[1], urgent)?.Status == JobStatus.Running);

        Assert.Equal(IdOf(nodes[0]), JobOn(nodes[1], urgent)!.Node);
        Assert.Equal(JobStatus.Queued, JobOn(nodes[1], older)!.Status);
        Assert.Empty(IntentsOn(nodes[0], older));
    }

    // L2-024 AC2: with slots 2 and 3 queued jobs, the node runs at most 2 at the same time, with peers on the mesh.
    [Fact]
    public async Task Two_slots_run_two_of_three_queued_jobs()
    {
        var nodes = await FactoryAsync(2);
        var ids = new[] { await SubmitAsync(nodes[1], "One"), await SubmitAsync(nodes[1], "Two"), await SubmitAsync(nodes[1], "Three") };
        await Replicated(nodes, ids);

        await SetAsync(nodes[0], new JsonObject { ["accepting"] = true, ["slots"] = 2 });
        await Drive(() => Worker(nodes[0]).RunningCount == 2);
        await Settle(2000);

        Assert.Equal(2, Worker(nodes[0]).RunningCount);
        Assert.Equal(2, Runs(nodes[0]));
        Assert.Equal(0, Runs(nodes[1]));
        Assert.Single(ids, id => JobOn(nodes[1], id)!.Status == JobStatus.Queued);
    }

    // L2-024 AC3 and L2-022 AC1: a node that is paused, or lacks a capability, sends no intent; an eligible one claims.
    [Fact]
    public async Task Only_eligible_nodes_send_claim_intents()
    {
        var nodes = await FactoryAsync(3);
        await SetAsync(nodes[0], new JsonObject { ["accepting"] = false });
        await SetAsync(nodes[1], new JsonObject { ["accepting"] = true });
        await SetAsync(nodes[2], new JsonObject { ["accepting"] = true, ["labels"] = new JsonArray("gpu") });

        var gpu = await SubmitAsync(nodes[0], "Needs a GPU", requires: ["label:gpu"]);
        await Drive(() => JobOn(nodes[0], gpu)?.Status == JobStatus.Running);
        var implement = await SubmitAsync(nodes[0], "Implement it");
        await Drive(() => JobOn(nodes[0], implement)?.Status == JobStatus.Running);
        await Settle(1000);

        Assert.Equal([IdOf(nodes[2])], IntentsOn(nodes[0], gpu).Select(i => i.Node).Distinct());
        Assert.Equal(IdOf(nodes[2]), JobOn(nodes[0], gpu)!.Node);
        Assert.Equal([IdOf(nodes[1])], IntentsOn(nodes[0], implement).Select(i => i.Node).Distinct());
        Assert.Equal(IdOf(nodes[1]), JobOn(nodes[0], implement)!.Node);
        Assert.Equal(0, Runs(nodes[0]));
    }

    // Isolated mode: a node with no peers claims at once, without waiting for a window.
    [Fact]
    public async Task A_node_with_no_peers_claims_without_a_claim_window()
    {
        var nodes = await FactoryAsync(1);
        await SetAsync(nodes[0], new JsonObject { ["accepting"] = true });
        var id = await SubmitAsync(nodes[0], "Alone");
        await TestNode.Eventually(() => JobOn(nodes[0], id)?.Status == JobStatus.Running);
        Assert.Empty(IntentsOn(nodes[0], id));
    }
}
