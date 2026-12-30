// Traces to: L2-325 AC1–AC8
using System.Net;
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
using Tutti.Node.Workflows;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class WorkflowChainingTests : IAsyncDisposable
{
    private const string WorkflowsUrl = "/api/workflows";
    private const string JobsUrl = "/api/jobs";
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    private readonly List<IAsyncDisposable> _cleanup = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var item in _cleanup) await item.DisposeAsync();
    }

    private T Track<T>(T item) where T : IAsyncDisposable
    {
        _cleanup.Add(item);
        return item;
    }

    // L2-325 AC2–3: only the submitting node knows the full state of these runs.
    [Fact]
    public void Replay_requires_a_complete_release_from_the_origin()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var created = new JobCreated
        {
            JobId = Guid.NewGuid(), Origin = Guid.NewGuid(), Timestamp = 1, Sequence = 1,
            Draft = new() { DependsOnWorkflows = [first, second] },
        };
        var release = new JobWorkflowDependenciesMet
        {
            JobId = created.JobId, Origin = created.Origin, Timestamp = 2, Sequence = 2,
            Workflows = [new(first, "Build", "Succeeded", []), new(second, "Test", "Succeeded", [])],
        };
        Assert.Equal(JobStatus.Blocked, JobReducer.Reduce([created, release with { Origin = Guid.NewGuid() }])!.Status);
        Assert.Equal(JobStatus.Blocked, JobReducer.Reduce([created, release with { Workflows = [release.Workflows[0]] }])!.Status);
        Assert.Equal(JobStatus.Queued, JobReducer.Reduce([release, created, release])!.Status);
    }

    private static JsonObject WorkflowCard(int id, string title, params int[] after) => new()
    {
        ["id"] = id,
        ["title"] = title,
        ["prompt"] = $"Complete {title}.",
        ["x"] = id * 40,
        ["y"] = 44,
        ["after"] = new JsonArray(after.Select(i => (JsonNode)i).ToArray()),
    };

    private static JsonObject PauseCard(int id, string title, bool email, params int[] after) => new()
    {
        ["id"] = id,
        ["title"] = title,
        ["kind"] = "pause",
        ["prompt"] = $"Approve {title}.",
        ["emailWhenPaused"] = email,
        ["x"] = id * 40,
        ["y"] = 44,
        ["after"] = new JsonArray(after.Select(i => (JsonNode)i).ToArray()),
    };

    private static JsonObject NestedCard(int id, string title, JsonObject nestedDef, params int[] after) => new()
    {
        ["id"] = id,
        ["title"] = title,
        ["kind"] = "workflow",
        ["prompt"] = "",
        ["workflow"] = nestedDef.DeepClone(),
        ["x"] = id * 40,
        ["y"] = 44,
        ["after"] = new JsonArray(after.Select(i => (JsonNode)i).ToArray()),
    };

    private static JsonObject WorkflowDef(string title, params JsonObject[] cards) => new()
    {
        ["title"] = title,
        ["cards"] = new JsonArray(cards),
    };

    private static JsonObject WorkflowBody(Guid id, JsonObject definition, Guid[]? dependsOn = null, Guid[]? dependsOnWorkflows = null)
    {
        var body = new JsonObject
        {
            ["id"] = id,
            ["definition"] = definition,
        };
        if (dependsOn is not null)
            body["dependsOn"] = new JsonArray([.. dependsOn.Select(g => (JsonNode)g.ToString())]);
        if (dependsOnWorkflows is not null)
            body["dependsOnWorkflows"] = new JsonArray([.. dependsOnWorkflows.Select(g => (JsonNode)g.ToString())]);
        return body;
    }

    private static JsonObject JobBody(string title, Guid[]? dependsOn = null, Guid[]? dependsOnWorkflows = null, bool localOnly = false)
    {
        var body = new JsonObject
        {
            ["title"] = title,
            ["prompt"] = $"Run {title} ({Guid.NewGuid()}).",
            ["maxAttempts"] = 1,
        };
        if (localOnly) body["localOnly"] = true;
        if (dependsOn is not null)
            body["dependsOn"] = new JsonArray([.. dependsOn.Select(g => (JsonNode)g.ToString())]);
        if (dependsOnWorkflows is not null)
            body["dependsOnWorkflows"] = new JsonArray([.. dependsOnWorkflows.Select(g => (JsonNode)g.ToString())]);
        return body;
    }

    private static void CompleteJob(TestNode node, Guid jobId, JobOutcome outcome = JobOutcome.Succeeded, string summary = "TUTTI_OK\ndone", string? branch = null)
    {
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var current = store.GetJob(jobId)!;
        if (current.Status == JobStatus.Queued)
        {
            ledger.Record(new JobClaimed { JobId = jobId, Node = ledger.NodeId });
            ledger.Record(new JobStarted { JobId = jobId, Node = ledger.NodeId });
        }
        var owner = store.GetJob(jobId)!.Node ?? ledger.NodeId;
        ledger.Record(new JobCompleted
        {
            JobId = jobId,
            Node = owner,
            Outcome = outcome,
            Summary = summary,
            ExitCode = outcome == JobOutcome.Succeeded ? 0 : 1,
            Branch = branch,
            Output = JsonSerializer.SerializeToElement(summary),
        });
    }

    private static Guid CardJobId(JsonObject run, int cardId) =>
        run["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == cardId)!["jobId"]!.GetValue<Guid>();

    // L2-325 AC1, AC3, AC8: All four combinations (Job->Job, Job->Workflow, Workflow->Job, Workflow->Workflow),
    // mixed prerequisite lists, immediate release when prerequisites already succeeded, and unchained parity.
    [Fact]
    public async Task All_four_combinations_and_mixed_lists_start_blocked_and_release_once_while_preserving_unchained_work()
    {
        var node = Track(await StartAsync(accepting: false));
        var client = node.Client;
        var ledger = node.Ledger;

        // Unchained job & unchained workflow preserve immediate Queued behavior.
        var unchainedJobRes = await client.PostAsJsonAsync(JobsUrl, JobBody("Unchained job"));
        Assert.Equal(HttpStatusCode.Accepted, unchainedJobRes.StatusCode);
        var unchainedJob = (await unchainedJobRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.Equal(JobStatus.Queued, ledger.GetJob(unchainedJob)!.Status);

        var unchainedWfId = Guid.NewGuid();
        var unchainedWfRes = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(unchainedWfId, WorkflowDef("Unchained workflow", WorkflowCard(1, "Step 1"))));
        Assert.Equal(HttpStatusCode.Accepted, unchainedWfRes.StatusCode);
        var unchainedWf = (await unchainedWfRes.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Queued", unchainedWf["status"]!.GetValue<string>());
        Assert.Equal(JobStatus.Queued, ledger.GetJob(CardJobId(unchainedWf, 1))!.Status);

        // Upstream active Job A and active Workflow W1.
        var jobARes = await client.PostAsJsonAsync(JobsUrl, JobBody("Job A"));
        var jobA = (await jobARes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var wf1Id = Guid.NewGuid();
        var wf1Res = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wf1Id, WorkflowDef("Workflow W1", WorkflowCard(1, "W1 root"))));
        var wf1 = (await wf1Res.Content.ReadFromJsonAsync<JsonObject>())!;
        var wf1Job = CardJobId(wf1, 1);

        // 1. Job -> Job
        var jobAfterJobRes = await client.PostAsJsonAsync(JobsUrl, JobBody("Job after Job A", dependsOn: [jobA]));
        Assert.Equal(HttpStatusCode.Accepted, jobAfterJobRes.StatusCode);
        var jobAfterJob = (await jobAfterJobRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(jobAfterJob)!.Status);

        // 2. Job -> whole Workflow
        var jobAfterWfRes = await client.PostAsJsonAsync(JobsUrl, JobBody("Job after W1", dependsOnWorkflows: [wf1Id]));
        Assert.Equal(HttpStatusCode.Accepted, jobAfterWfRes.StatusCode);
        var jobAfterWfPayload = await jobAfterWfRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Blocked", jobAfterWfPayload.GetProperty("status").GetString());
        var jobAfterWf = jobAfterWfPayload.GetProperty("jobId").GetGuid();
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(jobAfterWf)!.Status);

        var rows = (await client.GetFromJsonAsync<JsonObject>(JobsUrl))!["items"]!.AsArray();
        var row = rows.Single(j => j!["jobId"]!.GetValue<Guid>() == jobAfterWf)!;
        Assert.Equal(wf1Id, row["dependsOnWorkflows"]![0]!.GetValue<Guid>());

        // 3. Workflow -> Job
        var wfAfterJobId = Guid.NewGuid();
        var wfAfterJobRes = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wfAfterJobId, WorkflowDef("Workflow after Job A", WorkflowCard(1, "Deploy")), dependsOn: [jobA]));
        Assert.Equal(HttpStatusCode.Accepted, wfAfterJobRes.StatusCode);
        var wfAfterJob = (await wfAfterJobRes.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Blocked", wfAfterJob["status"]!.GetValue<string>());
        Assert.Null(ledger.GetJob(CardJobId(wfAfterJob, 1))); // Deferred, no JobCreated emitted yet!

        // 4. Workflow -> whole Workflow
        var wfAfterWfId = Guid.NewGuid();
        var wfAfterWfRes = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wfAfterWfId, WorkflowDef("Workflow after W1", WorkflowCard(1, "Verify")), dependsOnWorkflows: [wf1Id]));
        Assert.Equal(HttpStatusCode.Accepted, wfAfterWfRes.StatusCode);
        var wfAfterWf = (await wfAfterWfRes.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Blocked", wfAfterWf["status"]!.GetValue<string>());
        Assert.Null(ledger.GetJob(CardJobId(wfAfterWf, 1)));

        // 5. Mixed lists (Job -> Job + Workflow, Workflow -> Job + Workflow)
        var mixedJobRes = await client.PostAsJsonAsync(JobsUrl,
            JobBody("Job after A and W1", dependsOn: [jobA], dependsOnWorkflows: [wf1Id]));
        Assert.Equal(HttpStatusCode.Accepted, mixedJobRes.StatusCode);
        var mixedJob = (await mixedJobRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(mixedJob)!.Status);

        var mixedWfId = Guid.NewGuid();
        var mixedWfRes = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(mixedWfId, WorkflowDef("Workflow after A and W1", WorkflowCard(1, "Announce")),
                dependsOn: [jobA], dependsOnWorkflows: [wf1Id]));
        Assert.Equal(HttpStatusCode.Accepted, mixedWfRes.StatusCode);
        var mixedWf = (await mixedWfRes.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Blocked", mixedWf["status"]!.GetValue<string>());

        // Complete Job A first: Job->Job and Workflow->Job release, while mixed & W1 waiters stay Blocked!
        CompleteJob(node.Node, jobA, summary: "Job A finished", branch: "tutti/job-a");
        await node.EventuallyAsync(async () =>
            ledger.GetJob(jobAfterJob)!.Status == JobStatus.Queued &&
            (await node.RunDetailAsync(wfAfterJobId))["status"]!.GetValue<string>() == "Queued");

        Assert.Equal(JobStatus.Blocked, ledger.GetJob(jobAfterWf)!.Status);
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(mixedJob)!.Status);
        Assert.Equal("Blocked", (await node.RunDetailAsync(wfAfterWfId))["status"]!.GetValue<string>());
        Assert.Equal("Blocked", (await node.RunDetailAsync(mixedWfId))["status"]!.GetValue<string>());

        // Complete W1: all W1 and mixed waiters release promptly (<= 2 s) and exactly once!
        var settledAt = node.Time.GetUtcNow();
        CompleteJob(node.Node, wf1Job, summary: "TUTTI_OK\nW1 done", branch: "tutti/w1");
        await node.EventuallyAsync(async () =>
            ledger.GetJob(jobAfterWf)!.Status == JobStatus.Queued &&
            ledger.GetJob(mixedJob)!.Status == JobStatus.Queued &&
            (await node.RunDetailAsync(wfAfterWfId))["status"]!.GetValue<string>() == "Queued" &&
            (await node.RunDetailAsync(mixedWfId))["status"]!.GetValue<string>() == "Queued",
            step: TimeSpan.FromMilliseconds(50));
        Assert.True(node.Time.GetUtcNow() - settledAt <= TimeSpan.FromSeconds(2));

        // Repeated ticks and replayed workflow request never duplicate jobs or releases.
        var svc = node.Node.Services.GetRequiredService<WorkflowService>();
        svc.Tick();
        svc.Tick();
        var replayed = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(mixedWfId, WorkflowDef("Workflow after A and W1", WorkflowCard(1, "Announce")),
                dependsOn: [jobA], dependsOnWorkflows: [wf1Id]));
        Assert.Equal(HttpStatusCode.Accepted, replayed.StatusCode);
        Assert.Single(ledger.EventsFor(jobAfterWf), e => e.Type == "JobWorkflowDependenciesMet");
        Assert.Single(ledger.EventsFor(mixedJob), e => e.Type == "JobWorkflowDependenciesMet");
        Assert.Single(ledger.EventsFor(CardJobId(await node.RunDetailAsync(mixedWfId), 1)).OfType<JobCreated>());

        // Submitting after prerequisites already succeeded releases immediately without remaining Blocked.
        var lateJobRes = await client.PostAsJsonAsync(JobsUrl,
            JobBody("Late job", dependsOn: [jobA], dependsOnWorkflows: [wf1Id]));
        Assert.Equal(HttpStatusCode.Accepted, lateJobRes.StatusCode);
        var lateJobPayload = await lateJobRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Queued", lateJobPayload.GetProperty("status").GetString());

        var lateWfId = Guid.NewGuid();
        var lateWfRes = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(lateWfId, WorkflowDef("Late workflow", WorkflowCard(1, "Late step")),
                dependsOn: [jobA], dependsOnWorkflows: [wf1Id]));
        Assert.Equal(HttpStatusCode.Accepted, lateWfRes.StatusCode);
        var lateWf = (await lateWfRes.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Queued", lateWf["status"]!.GetValue<string>());
    }

    // L2-325 AC2, AC3: Multi-branch workflow with parallel branches, pause, nested workflow, and peer worker:
    // no premature claim on peer, no premature jobs/pauses/sub-runs on waiting workflow, survives restart,
    // and peer worker receives workflow preamble context when released.
    [Fact]
    public async Task Whole_workflow_waits_for_all_branches_pauses_and_nested_runs_across_peers_and_restarts_with_preamble_context()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(clock, seed: 403);
        var dirA = Directory.CreateTempSubdirectory("tutti-chain-a-");
        try
        {
            var peerPrompts = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
            var peerB = Track(new TestNode().OnNetwork(network, clock, "b").JoinFactory(Studio));
            await peerB.InstallFakeAgentAsync();
            peerB.Services.GetRequiredService<FakeAgentRunner>().Script = (req, _) =>
            {
                var prompt = string.Join("\n", req.Arguments);
                peerPrompts[prompt] = prompt;
                if (req.Environment?.TryGetValue("TUTTI_OUTPUT_FILE", out var file) == true && file is not null)
                    File.WriteAllText(file, "TUTTI_OK\npeer finished");
                return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["peer finished"], new AgentRunResult(0, false)));
            };

            async Task Drive(Func<Task<bool>> cond)
            {
                for (var elapsed = 0; !await cond(); elapsed += 50)
                {
                    if (elapsed > 30_000) throw new TimeoutException("Timed out waiting for mesh state.");
                    await Task.Delay(5);
                    clock.Advance(TimeSpan.FromMilliseconds(50));
                }
            }

            Guid w1Id = Guid.NewGuid(), w2Id = Guid.NewGuid(), waitingJobId, branch1Job, nestedChildRunId, nestedJobId;
            await using (var nodeA = TestNode.WithData(dirA.FullName).OnNetwork(network, clock, "a").JoinFactory(Studio))
            {
                var clientA = await nodeA.CreateSessionClientAsync();
                await Drive(() => Task.FromResult(
                    nodeA.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online) &&
                    peerB.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)));

                // Keep peerB paused while setting up W1 so we control branch completion step by step.
                var clientB = await peerB.CreateSessionClientAsync();
                (await clientB.PutAsJsonAsync("/api/node/settings", new { accepting = false })).EnsureSuccessStatusCode();

                // W1 has two parallel branches:
                // Branch 1: Card 1 (job)
                // Branch 2: Card 2 (pause) -> Card 3 (nested workflow with inner job)
                var innerDef = WorkflowDef("Inner smoke suite", WorkflowCard(1, "Inner check"));
                var w1Def = WorkflowDef("Staging release",
                    WorkflowCard(1, "Build release artifact"),
                    PauseCard(2, "Approve staging", email: false),
                    NestedCard(3, "Run inner suite", innerDef, after: 2));

                var w1Res = await clientA.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(w1Id, w1Def));
                Assert.Equal(HttpStatusCode.Accepted, w1Res.StatusCode);
                var w1 = (await w1Res.Content.ReadFromJsonAsync<JsonObject>())!;
                branch1Job = CardJobId(w1, 1);
                nestedChildRunId = w1["subRuns"]![0]!["runId"]!.GetValue<Guid>();

                // Create Job B waiting on W1, and Workflow W2 (with a root pause + root job + root nested workflow) waiting on W1.
                var jobBRes = await clientA.PostAsJsonAsync(JobsUrl, JobBody("Publish release notes", dependsOnWorkflows: [w1Id]));
                Assert.Equal(HttpStatusCode.Accepted, jobBRes.StatusCode);
                waitingJobId = (await jobBRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

                var w2Def = WorkflowDef("Production deploy",
                    PauseCard(1, "Confirm production window", email: true),
                    WorkflowCard(2, "Deploy production"),
                    NestedCard(3, "Post-deploy smoke", WorkflowDef("Smoke", WorkflowCard(1, "Ping"))));
                var w2Res = await clientA.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(w2Id, w2Def, dependsOnWorkflows: [w1Id]));
                Assert.Equal(HttpStatusCode.Accepted, w2Res.StatusCode);
                var w2 = (await w2Res.Content.ReadFromJsonAsync<JsonObject>())!;
                Assert.Equal("Blocked", w2["status"]!.GetValue<string>());
                Assert.Equal("Blocked", w2["pauses"]![0]!["status"]!.ToString());
                Assert.True(w2["subRuns"]![0]!["deferred"]!.GetValue<bool>());

                // Replicate Job B to peerB and turn peerB accepting ON for waitingJobId test:
                // First finish Branch 1 on nodeA while Branch 2 is still Paused!
                CompleteJob(nodeA, branch1Job, summary: "TUTTI_OK\nArtifact built v2.4", branch: "tutti/staging-v2.4");
                await Drive(() => Task.FromResult(peerB.Services.GetRequiredService<LedgerStore>().GetJob(waitingJobId) is not null));

                // Enable peerB worker now while W1 still has Branch 2 paused: peerB MUST NOT claim waitingJobId or any W2 job!
                (await clientB.PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 4 })).EnsureSuccessStatusCode();
                clock.Advance(TimeSpan.FromSeconds(3));
                await Task.Delay(30);

                Assert.Equal(JobStatus.Blocked, nodeA.Services.GetRequiredService<LedgerStore>().GetJob(waitingJobId)!.Status);
                Assert.Equal(JobStatus.Blocked, peerB.Services.GetRequiredService<LedgerStore>().GetJob(waitingJobId)!.Status);
                Assert.Empty(peerPrompts);
                var w2StillBlocked = (await clientA.GetFromJsonAsync<JsonObject>($"{WorkflowsUrl}/{w2Id}"))!;
                Assert.Equal("Blocked", w2StillBlocked["status"]!.GetValue<string>());
                Assert.Null(nodeA.Services.GetRequiredService<LedgerStore>().GetJob(CardJobId(w2StillBlocked, 2)));

                // Continue W1's pause -> launches nested workflow, which peerB hasn't finished yet if we pause peerB first.
                (await clientB.PutAsJsonAsync("/api/node/settings", new { accepting = false })).EnsureSuccessStatusCode();
                (await clientA.PostAsync($"{WorkflowsUrl}/{w1Id}/pauses/2/continue", null)).EnsureSuccessStatusCode();
                var childDetail = (await clientA.GetFromJsonAsync<JsonObject>($"{WorkflowsUrl}/{nestedChildRunId}"))!;
                nestedJobId = CardJobId(childDetail, 1);

                // Nested workflow is active -> Job B and W2 STILL stay Blocked!
                nodeA.Services.GetRequiredService<WorkflowService>().Tick();
                Assert.Equal(JobStatus.Blocked, nodeA.Services.GetRequiredService<LedgerStore>().GetJob(waitingJobId)!.Status);
                Assert.Equal("Blocked", (await clientA.GetFromJsonAsync<JsonObject>($"{WorkflowsUrl}/{w2Id}"))!["status"]!.GetValue<string>());
            }

            // Restart nodeA, finish nested workflow job, and enable peerB so peerB claims and runs released Job B!
            await using var restartedA = TestNode.WithData(dirA.FullName).OnNetwork(network, clock, "a").JoinFactory(Studio);
            var clientRestarted = await restartedA.CreateSessionClientAsync();
            CompleteJob(restartedA, nestedJobId, summary: "TUTTI_OK\nInner smoke passed", branch: "tutti/smoke-ok");

            (await (await peerB.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 4 }))
                .EnsureSuccessStatusCode();

            await Drive(async () =>
            {
                var jobB = restartedA.Services.GetRequiredService<LedgerStore>().GetJob(waitingJobId);
                var w2 = await clientRestarted.GetFromJsonAsync<JsonObject>($"{WorkflowsUrl}/{w2Id}");
                return jobB?.Status == JobStatus.Succeeded && w2?["status"]?.GetValue<string>() != "Blocked";
            });

            // Peer B ran "Publish release notes" with workflow preamble context naming "Staging release"!
            var jobBPrompt = peerPrompts.Values.Single(p => p.Contains("Publish release notes", StringComparison.Ordinal));
            Assert.Contains("This job runs after these workflows, which succeeded:", jobBPrompt);
            Assert.Contains("Staging release", jobBPrompt);
            Assert.Contains(w1Id.ToString(), jobBPrompt);

            // W2 released once: root pause is now Paused, root job & root sub-run created once.
            var releasedW2 = (await clientRestarted.GetFromJsonAsync<JsonObject>($"{WorkflowsUrl}/{w2Id}"))!;
            Assert.Equal("Paused", releasedW2["pauses"]![0]!["status"]!.ToString());
            Assert.False(releasedW2["subRuns"]![0]!["deferred"]?.GetValue<bool>() ?? false);
            Assert.NotNull(restartedA.Services.GetRequiredService<LedgerStore>().GetJob(CardJobId(releasedW2, 2)));
        }
        finally { dirA.Delete(true); }
    }

    // L2-325 AC2: Task-generator review and automatic step repair keep downstream jobs and workflows Blocked until settled.
    [Fact]
    public async Task Task_generator_reviews_and_automatic_repairs_keep_waiters_blocked_until_every_task_and_repair_finishes()
    {
        var node = Track(await StartAsync(accepting: false));
        var client = node.Client;
        var ledger = node.Ledger;

        var genCard = WorkflowCard(1, "Plan tasks");
        genCard["generation"] = "review";
        var repairCard = WorkflowCard(2, "Flaky step");
        repairCard["onFailure"] = "repair";

        var w1Id = Guid.NewGuid();
        var w1Res = await client.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(w1Id, WorkflowDef("Generator & Repair W1", genCard, repairCard)));
        w1Res.EnsureSuccessStatusCode();
        var w1 = (await w1Res.Content.ReadFromJsonAsync<JsonObject>())!;
        var genJobId = CardJobId(w1, 1);
        var flakyJobId = CardJobId(w1, 2);

        var waitingJobRes = await client.PostAsJsonAsync(JobsUrl, JobBody("After generator and repair", dependsOnWorkflows: [w1Id]));
        var waitingJobId = (await waitingJobRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var w2Id = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(w2Id, WorkflowDef("Downstream W2", WorkflowCard(1, "Ship")), dependsOnWorkflows: [w1Id]))).EnsureSuccessStatusCode();

        // Generator finishes with 1 task awaiting review; flaky job fails once and triggers repair!
        var genJson = """{"tasks":[{"title":"Generated child","prompt":"Do generated work."}]}""";
        var l = node.Node.Services.GetRequiredService<LocalLedger>();
        l.Record(new JobClaimed { JobId = genJobId, Node = l.NodeId });
        l.Record(new JobStarted { JobId = genJobId, Node = l.NodeId });
        l.Record(new JobCompleted
        {
            JobId = genJobId, Node = l.NodeId, Outcome = JobOutcome.Succeeded, Summary = genJson, ExitCode = 0,
            Output = JsonDocument.Parse(genJson).RootElement.Clone(),
        });
        CompleteJob(node.Node, flakyJobId, JobOutcome.Failed, "TUTTI_FAILED\nTransient error");

        var svc = node.Node.Services.GetRequiredService<WorkflowService>();
        svc.Tick();

        // W1 is now in Needs review + has a queued Repair job -> waiters MUST still be Blocked!
        var w1Mid = await node.RunDetailAsync(w1Id);
        Assert.True(w1Mid["hasPendingWork"]!.GetValue<bool>());
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(waitingJobId)!.Status);
        Assert.Equal("Blocked", (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>());

        // Complete the repair job, but generator is STILL awaiting review -> waiters MUST still be Blocked!
        var repairJobId = CardJobId(w1Mid, 2);
        Assert.NotEqual(flakyJobId, repairJobId);
        CompleteJob(node.Node, repairJobId);
        svc.Tick();
        Assert.Equal("Needs review", (await node.RunDetailAsync(w1Id))["status"]!.GetValue<string>());
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(waitingJobId)!.Status);
        Assert.Equal("Blocked", (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>());

        // Approve the generated task -> task is Queued -> waiters STILL Blocked until generated task finishes!
        (await client.PostAsync($"{WorkflowsUrl}/{w1Id}/tasks/1/approve", null)).EnsureSuccessStatusCode();
        svc.Tick();
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(waitingJobId)!.Status);
        Assert.Equal("Blocked", (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>());

        var w1WithTasks = await node.RunDetailAsync(w1Id);
        var generatedTaskJobId = w1WithTasks["taskLists"]![0]!["tasks"]![0]!["jobId"]!.GetValue<Guid>();
        CompleteJob(node.Node, generatedTaskJobId);

        await node.EventuallyAsync(async () =>
            ledger.GetJob(waitingJobId)!.Status == JobStatus.Queued &&
            (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>() == "Queued");
    }

    // L2-325 AC4, AC5, AC7: Transitive chains execute in order, upstream failure/cancel cascades down the whole chain
    // with dependency-failed reasons and stops loop schedules, cancelling a Blocked waiter leaves upstream work running,
    // and GET /api/jobs/{id}, GET /api/workflows/{id}, and GET /api/workflows expose RunsAfter, WaitingOnIt, and Blocked summaries.
    [Fact]
    public async Task Transitive_chains_failure_cascades_blocked_cancellation_and_chain_links_work_end_to_end()
    {
        var node = Track(await StartAsync(accepting: false));
        var client = node.Client;
        var ledger = node.Ledger;

        // Part A: Ordered transitive execution: Job A -> Workflow W1 -> Job B -> Workflow W2
        var jobA = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Stage 1 Job A")))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var w1Id = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(w1Id, WorkflowDef("Stage 2 W1", WorkflowCard(1, "W1 step")), dependsOn: [jobA]))).EnsureSuccessStatusCode();

        var jobB = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Stage 3 Job B", dependsOnWorkflows: [w1Id])))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var w2Id = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(w2Id, WorkflowDef("Stage 4 W2", WorkflowCard(1, "W2 step")), dependsOn: [jobB], dependsOnWorkflows: [w1Id]))).EnsureSuccessStatusCode();

        // Check GET /api/workflows Recent() summary for Blocked W2 ("Waiting for “Stage 2 W1” and 1 job")
        var recent = (await client.GetFromJsonAsync<JsonArray>(WorkflowsUrl))!;
        var w2Summary = recent.Select(x => x!.AsObject()).Single(x => x["id"]!.GetValue<Guid>() == w2Id);
        Assert.Equal("Blocked", w2Summary["status"]!.GetValue<string>());
        Assert.Equal("Stage 2 W1", w2Summary["step"]!.GetValue<string>());
        Assert.Equal("1 job", w2Summary["cause"]!.GetValue<string>());

        // Check GET /api/jobs/{jobA} WaitingOnIt includes direct W1 and transitive Blocked Job B & W2!
        var jobADetail = (await client.GetFromJsonAsync<JsonObject>($"{JobsUrl}/{jobA}"))!;
        var waitingOnA = jobADetail["waitingOnIt"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Contains(waitingOnA, x => x["kind"]!.GetValue<string>() == "workflow" && x["id"]!.GetValue<Guid>() == w1Id && x["direct"]!.GetValue<bool>());
        Assert.Contains(waitingOnA, x => x["kind"]!.GetValue<string>() == "job" && x["id"]!.GetValue<Guid>() == jobB);
        Assert.Contains(waitingOnA, x => x["kind"]!.GetValue<string>() == "workflow" && x["id"]!.GetValue<Guid>() == w2Id);

        // Check GET /api/workflows/{w2Id} RunsAfter includes W1 and Job B!
        var w2DetailBefore = (await client.GetFromJsonAsync<JsonObject>($"{WorkflowsUrl}/{w2Id}"))!;
        var w2RunsAfter = w2DetailBefore["runsAfter"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Contains(w2RunsAfter, x => x["kind"]!.GetValue<string>() == "workflow" && x["id"]!.GetValue<Guid>() == w1Id);
        Assert.Contains(w2RunsAfter, x => x["kind"]!.GetValue<string>() == "job" && x["id"]!.GetValue<Guid>() == jobB);

        // Advance Stage 1 -> Stage 2 -> Stage 3 -> Stage 4 strictly in order.
        CompleteJob(node.Node, jobA);
        await node.EventuallyAsync(async () => (await node.RunDetailAsync(w1Id))["status"]!.GetValue<string>() == "Queued");
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(jobB)!.Status);
        Assert.Equal("Blocked", (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>());

        var w1Job = CardJobId(await node.RunDetailAsync(w1Id), 1);
        CompleteJob(node.Node, w1Job);
        await node.EventuallyAsync(() => ledger.GetJob(jobB)!.Status == JobStatus.Queued);
        Assert.Equal("Blocked", (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>());

        CompleteJob(node.Node, jobB);
        await node.EventuallyAsync(async () => (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>() == "Queued");

        // Part B: Cancelling a Blocked waiting workflow cancels ONLY that waiter and its downstream dependents while upstream keeps running.
        var upWfId = Guid.NewGuid();
        var upWf = await (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(upWfId, WorkflowDef("Upstream running W", WorkflowCard(1, "Keep going"))))).Content.ReadFromJsonAsync<JsonObject>();
        var upWfJob = CardJobId(upWf!, 1);

        var midWfId = Guid.NewGuid();
        var loopCard = WorkflowCard(1, "Repeating deploy");
        loopCard["loop"] = new JsonObject { ["interval"] = "every 1 hour", ["seconds"] = 3600, ["scope"] = "workflow" };
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(midWfId, WorkflowDef("Blocked middle W", loopCard), dependsOnWorkflows: [upWfId]))).EnsureSuccessStatusCode();

        var downJob = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Downstream of middle W", dependsOnWorkflows: [midWfId])))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        (await client.PostAsync($"{WorkflowsUrl}/{midWfId}/stop", null)).EnsureSuccessStatusCode();
        await node.EventuallyAsync(() => ledger.GetJob(downJob)!.Status == JobStatus.Cancelled);

        var midAfterCancel = await node.RunDetailAsync(midWfId);
        Assert.Equal("Cancelled", midAfterCancel["status"]!.GetValue<string>());
        Assert.DoesNotContain(node.Node.Services.GetRequiredService<WorkflowSchedules>().Active(), s => s.Id == midWfId);
        Assert.Equal($"dependency-failed: workflow:{midWfId}", ledger.GetJob(downJob)!.Reason);
        // Upstream workflow and its job are completely unaffected!
        Assert.Equal("Queued", (await node.RunDetailAsync(upWfId))["status"]!.GetValue<string>());
        Assert.Equal(JobStatus.Queued, ledger.GetJob(upWfJob)!.Status);

        // Part C: Upstream workflow failure keeps downstream waiters Blocked (never auto-cancelled); explicit stop cancels the chain.
        var wWait1 = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wWait1, WorkflowDef("Waiter W1", WorkflowCard(1, "Never starts")), dependsOnWorkflows: [upWfId]))).EnsureSuccessStatusCode();
        var jWait2 = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Waiter J2", dependsOnWorkflows: [wWait1])))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var wWait3 = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wWait3, WorkflowDef("Waiter W3", WorkflowCard(1, "Never starts either")), dependsOn: [jWait2]))).EnsureSuccessStatusCode();

        CompleteJob(node.Node, upWfJob, JobOutcome.Failed, "TUTTI_FAILED\nBuild broken");
        await node.EventuallyAsync(async () => (await node.RunDetailAsync(upWfId))["status"]!.GetValue<string>() == "Failed");
        Assert.Equal("Blocked", (await node.RunDetailAsync(wWait1))["status"]!.GetValue<string>());
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(jWait2)!.Status);
        Assert.Equal("Blocked", (await node.RunDetailAsync(wWait3))["status"]!.GetValue<string>());

        (await client.PostAsync($"{WorkflowsUrl}/{wWait1}/stop", null)).EnsureSuccessStatusCode();
        await node.EventuallyAsync(async () =>
            (await node.RunDetailAsync(wWait1))["status"]!.GetValue<string>() == "Cancelled" &&
            ledger.GetJob(jWait2)!.Status == JobStatus.Cancelled &&
            (await node.RunDetailAsync(wWait3))["status"]!.GetValue<string>() == "Cancelled");

        Assert.Equal($"dependency-failed: workflow:{wWait1}", ledger.GetJob(jWait2)!.Reason);
        Assert.Equal($"dependency-failed: {jWait2}", (await node.RunDetailAsync(wWait3))["waitReason"]!.GetValue<string>());
    }

    // L2-325 AC6: All invalid chaining choices are refused before creating any job or workflow run.
    [Fact]
    public async Task Invalid_chaining_choices_cycles_scope_schedule_conflicts_client_tokens_and_replay_mismatches_are_refused()
    {
        var node = Track(await StartAsync(accepting: false));
        var client = node.Client;
        var ledger = node.Ledger;

        // Seed active job, failed job, cancelled job, local-only job, active workflow with nested child, failed workflow, cancelled workflow, local-only workflow.
        var activeJob = (await (await client.PostAsJsonAsync(JobsUrl, new JsonObject
        {
            ["title"] = "Active dedup job",
            ["prompt"] = "Run active job",
            ["dedupKey"] = "chain-cycle-key",
            ["maxAttempts"] = 1,
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var failedJob = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Failed job")))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        CompleteJob(node.Node, failedJob, JobOutcome.Failed, "failed");

        var cancelledJob = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Cancelled job")))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        (await client.PostAsync($"{JobsUrl}/{cancelledJob}/cancel", null)).EnsureSuccessStatusCode();

        var localJob = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Local job", localOnly: true)))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        // Active workflow with launched nested child run (so child run exists in workflow_runs with ParentRunId != null)
        var parentWithNestedId = Guid.NewGuid();
        var parentWithNested = await (await client.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(parentWithNestedId,
            WorkflowDef("Parent with nested", NestedCard(1, "Child step", WorkflowDef("Child", WorkflowCard(1, "Inner")))))))
            .Content.ReadFromJsonAsync<JsonObject>();
        var nestedChildRunId = parentWithNested!["subRuns"]![0]!["runId"]!.GetValue<Guid>();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{WorkflowsUrl}/{nestedChildRunId}")).StatusCode);

        // Failed workflow & cancelled workflow & local-only workflow
        var failedWfId = Guid.NewGuid();
        var failedWf = await (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(failedWfId, WorkflowDef("Failed W", WorkflowCard(1, "Fail"))))).Content.ReadFromJsonAsync<JsonObject>();
        CompleteJob(node.Node, CardJobId(failedWf!, 1), JobOutcome.Failed, "TUTTI_FAILED\nboom");

        var cancelledWfId = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(cancelledWfId, WorkflowDef("Cancelled W", WorkflowCard(1, "Stop"))))).EnsureSuccessStatusCode();
        (await client.PostAsync($"{WorkflowsUrl}/{cancelledWfId}/stop", null)).EnsureSuccessStatusCode();

        var localWfId = Guid.NewGuid();
        var localWfDef = WorkflowDef("Local W", WorkflowCard(1, "Local step"));
        localWfDef["localOnly"] = true;
        (await client.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(localWfId, localWfDef))).EnsureSuccessStatusCode();

        // Workflow waiting on activeJob (for transitive dedup cycle test: activeJob -> wfOnActive -> dedup onto activeJob!)
        var wfOnActiveId = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wfOnActiveId, WorkflowDef("Wf on activeJob", WorkflowCard(1, "Step")), dependsOn: [activeJob]))).EnsureSuccessStatusCode();

        var choices = (await client.GetFromJsonAsync<JsonArray>(WorkflowsUrl + "?active=true"))!;
        Assert.Contains(choices, c => c!["id"]!.GetValue<Guid>() == localWfId && c["localOnly"]!.GetValue<bool>());
        Assert.DoesNotContain(choices, c => new[] { nestedChildRunId, failedWfId, cancelledWfId }.Contains(c!["id"]!.GetValue<Guid>()));

        var jobsBefore = (await client.GetFromJsonAsync<JsonObject>(JobsUrl))!["total"]!.GetValue<int>();
        var runsBefore = (await client.GetFromJsonAsync<JsonArray>(WorkflowsUrl))!.Count;

        // 1. Unknown job or workflow ID -> 400 unknown-dependency
        var unknownId = Guid.NewGuid();
        var r1 = await client.PostAsJsonAsync(JobsUrl, JobBody("Bad wf dep", dependsOnWorkflows: [unknownId]));
        Assert.Equal(HttpStatusCode.BadRequest, r1.StatusCode);
        Assert.Equal("unknown-dependency", (await r1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var r2 = await client.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(Guid.NewGuid(), WorkflowDef("Bad job dep", WorkflowCard(1, "S")), dependsOn: [unknownId]));
        Assert.Equal(HttpStatusCode.BadRequest, r2.StatusCode);
        Assert.Equal("unknown-dependency", (await r2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var r3 = await client.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(Guid.NewGuid(), WorkflowDef("Bad wf dep", WorkflowCard(1, "S")), dependsOnWorkflows: [unknownId]));
        Assert.Equal(HttpStatusCode.BadRequest, r3.StatusCode);
        Assert.Equal("unknown-dependency", (await r3.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        // 2. Malformed GUID, non-array, or > 32 combined dependencies -> 400
        var badGuidJob = JobBody("Malformed");
        badGuidJob["dependsOnWorkflows"] = new JsonArray("not-a-guid");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(JobsUrl, badGuidJob)).StatusCode);

        var nonArrayJob = JobBody("Non-array");
        nonArrayJob["dependsOnWorkflows"] = "123";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(JobsUrl, nonArrayJob)).StatusCode);

        var twenty = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(JobsUrl,
            JobBody("Too many", dependsOn: twenty, dependsOnWorkflows: twenty))).StatusCode);
        using var tooManyWorkflow = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(Guid.NewGuid(), WorkflowDef("Too many", WorkflowCard(1, "S")), dependsOn: twenty, dependsOnWorkflows: twenty));
        Assert.Equal(HttpStatusCode.BadRequest, tooManyWorkflow.StatusCode);
        Assert.Equal("invalid-dependency", (await tooManyWorkflow.Content.ReadFromJsonAsync<JsonObject>())?["code"]?.GetValue<string>());

        using var tooManyTemplatedJob = await client.PostAsJsonAsync("/api/jobs/templated", new
        {
            definition = new { title = "Too many", prompt = "Run the templated job." },
            dependsOn = twenty,
            dependsOnWorkflows = twenty,
        });
        Assert.Equal(HttpStatusCode.BadRequest, tooManyTemplatedJob.StatusCode);
        Assert.Equal("invalid-dependency", (await tooManyTemplatedJob.Content.ReadFromJsonAsync<JsonObject>())?["code"]?.GetValue<string>());

        // 3. Nested child workflow run ID -> 400 invalid-dependency
        var nestedJobRes = await client.PostAsJsonAsync(JobsUrl, JobBody("Wait on nested", dependsOnWorkflows: [nestedChildRunId]));
        Assert.Equal(HttpStatusCode.BadRequest, nestedJobRes.StatusCode);
        Assert.Equal("invalid-dependency", (await nestedJobRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var nestedWfRes = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(Guid.NewGuid(), WorkflowDef("Wait on nested", WorkflowCard(1, "S")), dependsOnWorkflows: [nestedChildRunId]));
        Assert.Equal(HttpStatusCode.BadRequest, nestedWfRes.StatusCode);
        Assert.Equal("invalid-dependency", (await nestedWfRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        // 4. Failed or Cancelled prerequisites -> 400 invalid-dependency
        foreach (var terminalWf in new[] { failedWfId, cancelledWfId })
        {
            var resJ = await client.PostAsJsonAsync(JobsUrl, JobBody("Wait terminal wf", dependsOnWorkflows: [terminalWf]));
            Assert.Equal(HttpStatusCode.BadRequest, resJ.StatusCode);
            Assert.Equal("invalid-dependency", (await resJ.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

            var resW = await client.PostAsJsonAsync(WorkflowsUrl,
                WorkflowBody(Guid.NewGuid(), WorkflowDef("Wait terminal wf", WorkflowCard(1, "S")), dependsOnWorkflows: [terminalWf]));
            Assert.Equal(HttpStatusCode.BadRequest, resW.StatusCode);
            Assert.Equal("invalid-dependency", (await resW.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        foreach (var terminalJob in new[] { failedJob, cancelledJob })
        {
            var resW = await client.PostAsJsonAsync(WorkflowsUrl,
                WorkflowBody(Guid.NewGuid(), WorkflowDef("Wait terminal job", WorkflowCard(1, "S")), dependsOn: [terminalJob]));
            Assert.Equal(HttpStatusCode.BadRequest, resW.StatusCode);
            Assert.Equal("invalid-dependency", (await resW.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }

        // 5. Direct or transitive cycles -> 400 dependency-cycle
        var selfWfId = Guid.NewGuid();
        var selfWfRes = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(selfWfId, WorkflowDef("Self wait", WorkflowCard(1, "S")), dependsOnWorkflows: [selfWfId]));
        Assert.Equal(HttpStatusCode.BadRequest, selfWfRes.StatusCode);
        Assert.Equal("dependency-cycle", (await selfWfRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var cycleJobRes = await client.PostAsJsonAsync(JobsUrl, new JsonObject
        {
            ["title"] = "Dedup cycle through workflow",
            ["prompt"] = "Run active job",
            ["dedupKey"] = "chain-cycle-key",
            ["dependsOnWorkflows"] = new JsonArray(wfOnActiveId.ToString()),
        });
        Assert.Equal(HttpStatusCode.BadRequest, cycleJobRes.StatusCode);
        Assert.Equal("dependency-cycle", (await cycleJobRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        // 6. Shared job or workflow referencing LocalOnly job or LocalOnly workflow -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(JobsUrl, JobBody("Shared on local wf", dependsOnWorkflows: [localWfId], localOnly: false))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(Guid.NewGuid(), WorkflowDef("Shared on local job", WorkflowCard(1, "S")), dependsOn: [localJob]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(Guid.NewGuid(), WorkflowDef("Shared on local wf", WorkflowCard(1, "S")), dependsOnWorkflows: [localWfId]))).StatusCode);

        // 7. dependsOnWorkflows combined with dependencyTrigger -> 400
        var triggerWithWf = JobBody("Trigger + wf", dependsOn: [activeJob], dependsOnWorkflows: [parentWithNestedId]);
        triggerWithWf["dependencyTrigger"] = "either";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(JobsUrl, triggerWithWf)).StatusCode);

        // 8. Runs after combined with Schedule for later (POST /api/schedules) -> 400
        var future = node.Time.GetUtcNow().AddHours(2).ToString("O");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/schedules", new JsonObject
        {
            ["startAt"] = future,
            ["job"] = JobBody("Scheduled chained job", dependsOnWorkflows: [parentWithNestedId]),
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/schedules", new JsonObject
        {
            ["startAt"] = future,
            ["definition"] = WorkflowDef("Scheduled chained wf", WorkflowCard(1, "S")),
            ["dependsOnWorkflows"] = new JsonArray(parentWithNestedId.ToString()),
        })).StatusCode);

        // 9. Client token sending dependsOnWorkflows -> 400, and calling /api/workflows -> 403
        var tokenRes = await client.PostAsJsonAsync("/api/client-tokens", new { name = "CI Runner" });
        tokenRes.EnsureSuccessStatusCode();
        var token = (await tokenRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        var apiClient = node.Node.CreateClient();
        apiClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await apiClient.PostAsJsonAsync(JobsUrl, JobBody("Client wf wait", dependsOnWorkflows: [parentWithNestedId]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await apiClient.PostAsJsonAsync(WorkflowsUrl, WorkflowBody(Guid.NewGuid(), WorkflowDef("Client wf", WorkflowCard(1, "S"))))).StatusCode);

        // 10. Replaying an existing workflow request ID with different dependsOn or dependsOnWorkflows -> 409 Conflict
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wfOnActiveId, WorkflowDef("Wf on activeJob", WorkflowCard(1, "Step")), dependsOn: []))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(wfOnActiveId, WorkflowDef("Wf on activeJob", WorkflowCard(1, "Step")), dependsOn: [activeJob], dependsOnWorkflows: [parentWithNestedId]))).StatusCode);

        // Verify none of the rejected requests created any job or workflow run!
        Assert.Equal(jobsBefore, (await client.GetFromJsonAsync<JsonObject>(JobsUrl))!["total"]!.GetValue<int>());
        Assert.Equal(runsBefore, (await client.GetFromJsonAsync<JsonArray>(WorkflowsUrl))!.Count);

        // And LocalOnly job/workflow CAN wait on LocalOnly prerequisites!
        var okLocalJob = await client.PostAsJsonAsync(JobsUrl, JobBody("Local on local wf", dependsOnWorkflows: [localWfId], localOnly: true));
        Assert.Equal(HttpStatusCode.Accepted, okLocalJob.StatusCode);
        var okLocalWfDef = WorkflowDef("Local wf on local job & wf", WorkflowCard(1, "S"));
        okLocalWfDef["localOnly"] = true;
        var okLocalWf = await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(Guid.NewGuid(), okLocalWfDef, dependsOn: [localJob], dependsOnWorkflows: [localWfId]));
        Assert.Equal(HttpStatusCode.Accepted, okLocalWf.StatusCode);

        // 11. RemoteEventGate validates JobWorkflowDependenciesMet and ClearAll clears wait tables cleanly.
        var gate = node.Node.Services.GetRequiredService<RemoteEventGate>();
        var peerOrigin = Guid.NewGuid();
        Assert.NotNull(gate.Check(new JobWorkflowDependenciesMet
        {
            JobId = activeJob, Origin = peerOrigin, Sequence = 1, Timestamp = 100, Workflows = [],
        }));
        Assert.Null(gate.Check(new JobWorkflowDependenciesMet
        {
            JobId = activeJob, Origin = peerOrigin, Sequence = 1, Timestamp = 100,
            Workflows = [new WorkflowDependencyResult(parentWithNestedId, "Parent with nested", "Succeeded", [])],
        }));

        ledger.ClearAll();
        Assert.Empty((await client.GetFromJsonAsync<JsonArray>(WorkflowsUrl))!);
    }

    // L2-325 AC1, AC3, AC6, AC7: Parameterized templated job submission (POST /api/jobs/templated) supports
    // dependsOn and dependsOnWorkflows without persisting Runs after inside saved JobTemplate definitions,
    // and Clear job history preserves finished jobs still required by a Blocked waiting workflow.
    [Fact]
    public async Task Templated_job_launches_support_chaining_without_polluting_saved_templates_and_history_clear_preserves_workflow_prerequisites()
    {
        var node = Track(await StartAsync(accepting: false));
        var client = node.Client;
        var ledger = node.Ledger;

        var jobA = (await (await client.PostAsJsonAsync(JobsUrl, JobBody("Finished Job A")))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        CompleteJob(node.Node, jobA, summary: "TUTTI_OK\nJob A ready");

        var w1Id = Guid.NewGuid();
        var w1 = await (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(w1Id, WorkflowDef("Active W1", WorkflowCard(1, "Step 1"))))).Content.ReadFromJsonAsync<JsonObject>();
        var w1Job = CardJobId(w1!, 1);

        // Workflow W2 waits on both finished Job A and active W1 -> Clear job history must keep Job A so W2 doesn't lose its prerequisite!
        var w2Id = Guid.NewGuid();
        (await client.PostAsJsonAsync(WorkflowsUrl,
            WorkflowBody(w2Id, WorkflowDef("Waiting W2", WorkflowCard(1, "Deploy")), dependsOn: [jobA], dependsOnWorkflows: [w1Id])))
            .EnsureSuccessStatusCode();

        // Save a parameterized job template (no Runs after stored on template) and launch it chained after Job A and W1!
        var templateId = Guid.NewGuid();
        var templateDef = new JsonObject
        {
            ["title"] = "Deploy service",
            ["prompt"] = "Deploy release to {{env}}.",
            ["parameters"] = new JsonArray(new JsonObject { ["name"] = "env" }),
        };
        var saveRes = await client.PostAsJsonAsync("/api/jobs/templates", new JsonObject
        {
            ["id"] = templateId,
            ["revision"] = 0,
            ["definition"] = templateDef.DeepClone(),
        });
        saveRes.EnsureSuccessStatusCode();
        var savedTemplate = (await client.GetFromJsonAsync<JsonObject>($"/api/jobs/templates/{templateId}"))!;
        Assert.Null(savedTemplate["definition"]!["dependsOn"]);
        Assert.Null(savedTemplate["definition"]!["dependsOnWorkflows"]);

        var templatedRes = await client.PostAsJsonAsync("/api/jobs/templated", new JsonObject
        {
            ["definition"] = templateDef,
            ["templateId"] = templateId,
            ["values"] = new JsonArray(new JsonObject { ["name"] = "env", ["value"] = "staging" }),
            ["dependsOn"] = new JsonArray(jobA.ToString()),
            ["dependsOnWorkflows"] = new JsonArray(w1Id.ToString()),
        });
        Assert.Equal(HttpStatusCode.Accepted, templatedRes.StatusCode);
        var templatedPayload = await templatedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Blocked", templatedPayload.GetProperty("status").GetString());
        var templatedJobId = templatedPayload.GetProperty("jobId").GetGuid();

        // Clear job history while W2 and templatedJobId still wait on W1 and finished Job A -> Job A stays intact!
        (await client.DeleteAsync("/api/node/job-history")).EnsureSuccessStatusCode();
        Assert.NotNull(ledger.GetJob(jobA));

        // Finish W1 -> both templatedJobId and W2 release cleanly to Queued!
        CompleteJob(node.Node, w1Job, summary: "TUTTI_OK\nW1 complete");
        await node.EventuallyAsync(async () =>
            ledger.GetJob(templatedJobId)!.Status == JobStatus.Queued &&
            (await node.RunDetailAsync(w2Id))["status"]!.GetValue<string>() == "Queued");
    }
}
