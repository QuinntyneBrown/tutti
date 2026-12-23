// Traces to: L2-261 AC1–6. Real owner API, SQLite and ledger. No live agents.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private static JsonObject WorkflowStep(int id, JsonObject nested, int[] after,
        Guid? templateId = null, JsonArray? values = null, string? title = null)
    {
        var card = new JsonObject
        {
            ["id"] = id,
            ["title"] = title ?? nested["title"]!.GetValue<string>(),
            ["kind"] = "workflow",
            ["prompt"] = "",
            ["x"] = id * 40,
            ["y"] = 44,
            ["after"] = new JsonArray(after.Select(i => (JsonNode)i).ToArray()),
            ["workflow"] = nested.DeepClone(),
        };
        if (templateId is Guid tid) card["templateId"] = tid;
        if (values is not null) card["workflowValues"] = values.DeepClone();
        return card;
    }

    private static JsonObject ChildDefinition(string title, params JsonObject[] cards) => new()
    {
        ["title"] = title,
        ["cards"] = new JsonArray(cards),
    };

    private static JsonObject SubRun(JsonObject run, int card) =>
        run["subRuns"]!.AsArray().Single(s => s!["cardId"]!.GetValue<int>() == card)!.AsObject();

    [Fact]
    public async Task Nested_workflow_runs_in_dependency_order_passes_predecessors_and_survives_restart()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-nested-");
        var childDef = ChildDefinition("Verify build", Card(1), Card(2, 1));
        var request = Request(Card(1), WorkflowStep(2, childDef, [1]), Card(3, 2), Card(4));
        var parentId = request["id"]!.GetValue<Guid>();
        try
        {
            Guid job1, job3, job4, childRunId, childJob1, childJob2;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var run = await Start(owner, request);
                var ledger = node.Services.GetRequiredService<LedgerStore>();
                job1 = JobId(run, 1);
                job3 = JobId(run, 3);
                job4 = JobId(run, 4);
                var sub = SubRun(run, 2);
                childRunId = sub["runId"]!.GetValue<Guid>();
                Assert.Equal("Blocked", sub["status"]!.ToString());
                Assert.True(sub["deferred"]!.GetValue<bool>());
                Assert.Equal(JobStatus.Queued, ledger.GetJob(job1)!.Status);
                Assert.Equal(JobStatus.Queued, ledger.GetJob(job4)!.Status);
                Assert.Null(ledger.GetJob(job3));
                Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Url}/{childRunId}")).StatusCode);

                // Top-level list only shows the parent run.
                Assert.Single(node.Services.GetRequiredService<WorkflowStore>().Recent());

                // Job 1 succeeds -> child workflow launches with Job 1 as predecessor.
                Succeed(node, job1);
                node.Services.GetRequiredService<WorkflowService>().Tick();

                var parentDetail = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{parentId}"))!;
                var launchedSub = SubRun(parentDetail, 2);
                Assert.False(launchedSub["deferred"]?.GetValue<bool>() ?? false);
                Assert.Equal("Queued", launchedSub["status"]!.ToString());
                Assert.Null(ledger.GetJob(job3));

                var childDetail = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{childRunId}"))!;
                Assert.Equal(parentId, childDetail["parentRunId"]!.GetValue<Guid>());
                Assert.Equal(2, childDetail["parentCardId"]!.GetValue<int>());
                childJob1 = JobId(childDetail, 1);
                childJob2 = JobId(childDetail, 2);
                Assert.Equal([job1], ledger.GetJob(childJob1)!.Draft.DependsOn);
                Assert.Equal(JobStatus.Queued, ledger.GetJob(childJob1)!.Status);
                Assert.Equal([childJob1], ledger.GetJob(childJob2)!.Draft.DependsOn);
                Assert.Equal(JobStatus.Blocked, ledger.GetJob(childJob2)!.Status);

                // Still only one top-level run in Recent().
                Assert.Single(node.Services.GetRequiredService<WorkflowStore>().Recent());
            }

            // Restart node and finish child workflow -> releases Job 3 with child's leaf job.
            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await restarted.CreateSessionClientAsync();
            var replayed = await Start(client, request);
            Assert.Equal(parentId, replayed["id"]!.GetValue<Guid>());
            var store = restarted.Services.GetRequiredService<LedgerStore>();

            Succeed(restarted, childJob1);
            restarted.Services.GetRequiredService<WorkflowService>().Tick();
            Assert.Null(store.GetJob(job3));

            Succeed(restarted, childJob2);
            restarted.Services.GetRequiredService<WorkflowService>().Tick();

            Assert.NotNull(store.GetJob(job3));
            Assert.Equal(JobStatus.Queued, store.GetJob(job3)!.Status);
            Assert.Equal([childJob2], store.GetJob(job3)!.Draft.DependsOn);

            Succeed(restarted, job3);
            Succeed(restarted, job4);
            restarted.Services.GetRequiredService<WorkflowService>().Tick();

            var finalRun = (await client.GetFromJsonAsync<JsonObject>($"{Url}/{parentId}"))!;
            Assert.Equal("Succeeded", finalRun["status"]!.ToString());
            Assert.Equal("Succeeded", SubRun(finalRun, 2)["status"]!.ToString());

            // Leaving factory clears parent, child and subruns.
            store.ClearAll();
            Assert.Empty(restarted.Services.GetRequiredService<WorkflowStore>().Recent());
            Assert.Null(restarted.Services.GetRequiredService<WorkflowStore>().Get(parentId));
            Assert.Null(restarted.Services.GetRequiredService<WorkflowStore>().Get(childRunId));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Nested_workflow_parameters_bind_parent_tokens_defaults_and_round_trip_in_templates_and_files()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();

        var childJob = Card(1);
        childJob["prompt"] = "Check {{Issue}} in {{Env}}";
        var childDef = ChildDefinition("Parameterized child", childJob);
        childDef["parameters"] = new JsonArray(
            new JsonObject { ["name"] = "Issue" },
            new JsonObject { ["name"] = "Env", ["defaultValue"] = "staging" });

        // Save child as a template first.
        var childTemplateId = Guid.NewGuid();
        (await owner.PostAsJsonAsync(Templates, new JsonObject
        {
            ["id"] = childTemplateId, ["revision"] = 0, ["definition"] = childDef.DeepClone(),
        })).EnsureSuccessStatusCode();

        // Parent template binds Issue -> "Release {{Release}}" and leaves Env to child default.
        var parentTemplateId = Guid.NewGuid();
        var parentDef = new JsonObject
        {
            ["title"] = "Release pipeline",
            ["parameters"] = new JsonArray(new JsonObject { ["name"] = "Release" }),
            ["cards"] = new JsonArray(
                WorkflowStep(1, childDef, [], templateId: childTemplateId,
                    values: new JsonArray(new JsonObject { ["name"] = "Issue", ["value"] = "Release {{Release}}" }))),
        };
        (await owner.PostAsJsonAsync(Templates, new JsonObject
        {
            ["id"] = parentTemplateId, ["revision"] = 0, ["definition"] = parentDef.DeepClone(),
        })).EnsureSuccessStatusCode();

        var list = (await owner.GetFromJsonAsync<JsonArray>(Templates))!;
        var parentSummary = list.Single(t => t!["id"]!.GetValue<Guid>() == parentTemplateId)!;
        Assert.True(parentSummary["hasWorkflows"]!.GetValue<bool>());

        // File download/upload round-trip preserves nested workflow and bindings.
        var downloaded = await owner.GetFromJsonAsync<JsonObject>($"{Templates}/{parentTemplateId}/download");
        var uploaded = await owner.PostAsJsonAsync(Upload, downloaded);
        uploaded.EnsureSuccessStatusCode();
        var roundTripped = (await uploaded.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("workflow", roundTripped["cards"]![0]!["kind"]!.ToString());
        Assert.Equal("Release {{Release}}", roundTripped["cards"]![0]!["workflowValues"]![0]!["value"]!.ToString());

        // Deleting source child template leaves parent template and run intact.
        (await owner.DeleteAsync($"{Templates}/{childTemplateId}?revision=1")).EnsureSuccessStatusCode();

        // Running with Release="v2.4" resolves nested prompt and preserves source.
        var runReq = new JsonObject
        {
            ["id"] = Guid.NewGuid(),
            ["definition"] = parentDef.DeepClone(),
            ["values"] = new JsonArray(new JsonObject { ["name"] = "Release", ["value"] = "v2.4" }),
        };
        var run = await Start(owner, runReq);
        var childRunId = SubRun(run, 1)["runId"]!.GetValue<Guid>();
        var childRun = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{childRunId}"))!;
        var childJobId = JobId(childRun, 1);
        var job = node.Services.GetRequiredService<LedgerStore>().GetJob(childJobId)!;
        Assert.Equal("Check Release v2.4 in staging", job.Draft.Prompt);
        Assert.NotNull(run["source"]);

        // Missing required nested input is rejected before creating jobs.
        var missingReq = Request(WorkflowStep(1, childDef, []));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, missingReq)).StatusCode);

        // Unknown nested binding is rejected on save and run.
        var unknownBinding = Request(WorkflowStep(1, childDef, [],
            values: new JsonArray(new JsonObject { ["name"] = "Nope", ["value"] = "x" })));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, unknownBinding)).StatusCode);
    }

    [Fact]
    public async Task Nested_workflow_pauses_and_failures_propagate_to_parent_and_downstream_steps()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var jobs = node.Services.GetRequiredService<LedgerStore>();

        // Branch A: root pause-only nested workflow -> Job 2.
        // Branch B: Job 3 -> nested workflow 4 -> Job 5.
        // Branch C: nested workflow 6 (child job fails) -> Job 7.
        var pauseChild = ChildDefinition("Owner gate", Pause(1));
        var failingChild = ChildDefinition("Failing child", Card(1));
        var skippedChild = ChildDefinition("Skipped child", Card(1));
        var req = Request(
            WorkflowStep(1, pauseChild, []),
            Card(2, 1),
            Card(3),
            WorkflowStep(4, skippedChild, [3]),
            Card(5, 4),
            WorkflowStep(6, failingChild, []),
            Card(7, 6));

        var run = await Start(owner, req);
        var parentId = run["id"]!.GetValue<Guid>();
        var pauseChildId = SubRun(run, 1)["runId"]!.GetValue<Guid>();
        var skippedChildId = SubRun(run, 4)["runId"]!.GetValue<Guid>();
        var failingChildId = SubRun(run, 6)["runId"]!.GetValue<Guid>();

        Assert.Equal("Paused", SubRun(run, 1)["status"]!.ToString());
        Assert.Null(jobs.GetJob(JobId(run, 2)));
        Assert.True(Assert.Single(node.Services.GetRequiredService<WorkflowStore>().Recent()).HasPauses);

        // Continuing child pause advances parent and releases Job 2 without waiting for ledger events.
        (await owner.PostAsync(ContinueUrl(pauseChildId, 1), null)).EnsureSuccessStatusCode();
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.NotNull(jobs.GetJob(JobId(run, 2)));
        Assert.Equal(JobStatus.Queued, jobs.GetJob(JobId(run, 2))!.Status);

        // Failing Job 3 cancels Workflow 4 (never creating child run) and Job 5.
        var job3 = JobId(run, 3);
        ledger.Record(new JobClaimed { JobId = job3, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = job3, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Url}/{skippedChildId}")).StatusCode);

        // Failing child job inside Workflow 6 fails Workflow 6 and cancels Job 7.
        var failingChildRun = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{failingChildId}"))!;
        var failJob = JobId(failingChildRun, 1);
        ledger.Record(new JobClaimed { JobId = failJob, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = failJob, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
        node.Services.GetRequiredService<WorkflowService>().Tick();

        var parentAfter = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{parentId}"))!;
        Assert.Equal("Failed", parentAfter["status"]!.ToString());
        Assert.Equal("Succeeded", SubRun(parentAfter, 1)["status"]!.ToString());
        Assert.Equal("Cancelled", SubRun(parentAfter, 4)["status"]!.ToString());
        Assert.Equal("Failed", SubRun(parentAfter, 6)["status"]!.ToString());
        Assert.Equal("Cancelled", parentAfter["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == 5)!["status"]!.ToString());
        Assert.Equal("Cancelled", parentAfter["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == 7)!["status"]!.ToString());
    }

    [Fact]
    public async Task Nested_workflow_enforces_bounds_inherits_scope_and_works_with_preview_and_loops()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var owner = await node.CreateSessionClientAsync();

        // Depth > 4 rejected (depth 0 -> 1 -> 2 -> 3 -> 4 -> 5).
        var deep = ChildDefinition("L5", Card(1));
        for (var level = 4; level >= 1; level--)
            deep = ChildDefinition($"L{level}", WorkflowStep(1, deep, []));
        var tooDeep = Request(WorkflowStep(1, deep, []));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, tooDeep)).StatusCode);

        // Nested loop rejected.
        var withNestedLoop = Request(WorkflowStep(1, ChildDefinition("Looping", Loop(1)), []));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, withNestedLoop)).StatusCode);

        // Agent-only settings on workflow card rejected.
        var baseChild = ChildDefinition("Leaf", Card(1));
        foreach (var (key, val) in new (string, JsonNode?)[]
        {
            ("prompt", "non-empty"),
            ("generation", "auto"),
            ("pushBranch", true),
            ("emailWhenPaused", true),
            ("repository", new JsonObject { ["url"] = "https://example.org/r.git" }),
        })
        {
            var bad = WorkflowStep(1, baseChild, []);
            bad[key] = val;
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, Request(bad))).StatusCode);
        }

        // LocalOnly and RequiredAgent propagate from parent into child jobs; preview counts nested jobs.
        var scopedReq = Request(Card(1), WorkflowStep(2, ChildDefinition("Child", Card(1)), [1]));
        scopedReq["definition"]!["localOnly"] = true;
        scopedReq["definition"]!["requiredAgent"] = "codex";

        var preview = await owner.PostAsJsonAsync("/api/diagnostics/preview", scopedReq["definition"]);
        preview.EnsureSuccessStatusCode();
        var report = (await preview.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(2, report["cards"]!.AsArray().Count);
        Assert.Equal(1, report["dependent"]!.GetValue<int>());

        var scopedRun = await Start(owner, scopedReq);
        Succeed(node, JobId(scopedRun, 1));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var childId = SubRun(scopedRun, 2)["runId"]!.GetValue<Guid>();
        var childRun = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{childId}"))!;
        var childJob = node.Services.GetRequiredService<LedgerStore>().GetJob(JobId(childRun, 1))!;
        Assert.True(childJob.Draft.LocalOnly);
        Assert.Contains("agent:codex", childJob.Draft.RequiredCapabilities);

        // Top-level loop with downstream nested workflow waits for child completion before repeating.
        var loopReq = Request(Loop(1), WorkflowStep(2, ChildDefinition("Repeat child", Card(1)), [1]));
        var firstRun = await Start(owner, loopReq);
        Succeed(node, JobId(firstRun, 1));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var firstChildId = SubRun(firstRun, 2)["runId"]!.GetValue<Guid>();
        var firstChild = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{firstChildId}"))!;

        // Advance clock while child is still queued -> loop skips repeat.
        clock.Advance(TimeSpan.FromMinutes(30));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Equal(2, node.Services.GetRequiredService<WorkflowStore>().Recent().Count);

        // Complete child -> next tick repeats with fresh child run.
        Succeed(node, JobId(firstChild, 1));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        clock.Advance(TimeSpan.FromMinutes(30));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Equal(3, node.Services.GetRequiredService<WorkflowStore>().Recent().Count);
    }

    [Fact]
    public async Task Nested_workflow_supports_multi_level_cascades_schedules_and_enforces_total_step_cap()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var owner = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<LedgerStore>();

        // Total steps > 128 rejected: 5 nested workflow cards each with 30 jobs = 155 total steps > 128.
        var bigChildCards = Enumerable.Range(1, 30).Select(i => Card(i)).ToArray();
        var bigChild = ChildDefinition("Big child", bigChildCards);
        var overCap = Request(Enumerable.Range(1, 5).Select(i => WorkflowStep(i, bigChild, [])).ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, overCap)).StatusCode);

        // Two-level nesting: Grandparent (Workflow 1 -> Job 2) -> Parent (Workflow 1) -> Child (Job 1).
        var leaf = ChildDefinition("Leaf", Card(1));
        var middle = ChildDefinition("Middle", WorkflowStep(1, leaf, []));
        var grandReq = Request(WorkflowStep(1, middle, []), Card(2, 1));
        var grand = await Start(owner, grandReq);
        var midId = SubRun(grand, 1)["runId"]!.GetValue<Guid>();
        var mid = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{midId}"))!;
        var leafId = SubRun(mid, 1)["runId"]!.GetValue<Guid>();
        var leafRun = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{leafId}"))!;
        var leafJob = JobId(leafRun, 1);
        Assert.Null(store.GetJob(JobId(grand, 2)));

        Succeed(node, leafJob);
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var grandJob2 = store.GetJob(JobId(grand, 2));
        Assert.NotNull(grandJob2);
        Assert.Equal(JobStatus.Queued, grandJob2!.Status);
        Assert.Equal([leafJob], grandJob2.Draft.DependsOn);

        // Scheduling a workflow with a nested workflow launches parent and child when due.
        var startAt = clock.GetUtcNow().AddMinutes(10).ToString("O");
        var sched = await owner.PostAsJsonAsync("/api/schedules", new JsonObject
        {
            ["startAt"] = startAt,
            ["definition"] = ChildDefinition("Scheduled nested", WorkflowStep(1, leaf, [])),
        });
        Assert.Equal(HttpStatusCode.Created, sched.StatusCode);
        clock.Advance(TimeSpan.FromMinutes(11));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var runs = node.Services.GetRequiredService<WorkflowStore>().Recent();
        Assert.Contains(runs, r => r.Title == "Scheduled nested");
    }
}
