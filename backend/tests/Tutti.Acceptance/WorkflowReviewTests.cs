// Traces to: L2-093 AC11–14
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string BaseCommit = "0123456789abcdef0123456789abcdef01234567";
    private const string Change = "export function add(a,b) { return a+b; }\n";

    private static JsonObject QualityPlan(string mode = "review")
    {
        var request = Planner(mode);
        request["definition"]!["cards"]![0]!["prompt"] =
            "@issue-graph\n@quality-gate\nRead issues.\n@review-issue\nCheck behavior.\n@verify-integration\nRun clean tests.\n@each-issue\nShip one change.";
        return request;
    }

    private static void Submit(TestNode node, Guid id, string? artifact = Change, string change = Change, string? summary = null)
    {
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted
        {
            JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded, ExitCode = 0, Summary = summary,
            Output = JsonSerializer.SerializeToElement(new
            {
                commit = BaseCommit, summary = "Implemented addition.", checks = "node --test passed 12 cases", change
            }),
            Artifacts = artifact is null ? null : [ArtifactInfo.Describe(Guid.NewGuid(), "work.patch", Encoding.UTF8.GetBytes(artifact))],
        });
    }

    private static JsonElement Verdict(string decision = "accept", string commit = BaseCommit) =>
        JsonSerializer.SerializeToElement(new
        {
            decision, commit, checks = "node --test checked the boundary", reason = decision == "accept" ? "Includes boundary coverage." : "Add a negative boundary case."
        });

    private static Guid Latest(JsonObject run, int? id, string step) =>
        Batch(run)["tasks"]!.AsArray().Last(t => t!["id"]?.GetValue<int>() == id && t["check"]?["step"]?.ToString() == step)!["jobId"]!.GetValue<Guid>();

    // L2-093 AC15
    [Fact]
    public async Task Large_Codex_review_preserves_the_submission_and_only_targets_compatible_workers()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(owner, QualityPlan("auto"));
        Succeed(node, JobId(run, 1), Graph((4, [])));
        service.Tick();
        var first = Latest(await ReadRun(owner, run), 4, "work");
        Assert.Equal(["agent:codex"], store.GetJob(first)!.Draft.RequiredCapabilities);
        var change = new string('x', 20000);
        Submit(node, first, change, change, new string('s', 4000));
        service.Tick();
        var review = store.GetJob(Latest(await ReadRun(owner, run), 4, "review"))!.Draft;
        Assert.Contains(change, review.Prompt);
        Assert.True(review.Prompt.Length < 24 * 1024);
        Assert.Equal(["agent:codex", "input:codex-stdin"], review.RequiredCapabilities);
        Assert.False(Tutti.Node.Scheduling.Eligibility.CanTake(review, true, 1, ["agent:codex", "tool:git"]));
        Assert.True(Tutti.Node.Scheduling.Eligibility.CanTake(review, true, 1,
            ["agent:codex", "input:codex-stdin", "tool:git"]));
    }


    [Fact]
    public async Task Quality_review_rejects_then_accepts_and_checks_the_integrated_revision_separately()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(owner, QualityPlan());
        var approve = $"{Url}/{run["id"]}/tasks/1/approve";
        Succeed(node, JobId(run, 1), Graph((4, []), (5, [4])));
        service.Tick();
        Assert.Equal("Needs review", (await ReadRun(owner, run))["status"]!.ToString());
        (await owner.PostAsync(approve, null)).EnsureSuccessStatusCode();
        (await owner.PostAsync(approve, null)).EnsureSuccessStatusCode();
        var active = await ReadRun(owner, run);
        Assert.Equal(2, active["count"]!.GetValue<int>());
        var first = Latest(active, 4, "work");
        Submit(node, first);
        service.Tick();
        var review = Latest(await ReadRun(owner, run), 4, "review");
        var reviewJob = store.GetJob(review)!;
        Assert.Contains(first, reviewJob.Draft.DependsOn);
        Assert.Contains(Change, reviewJob.Draft.Prompt);
        Assert.Contains("Check behavior.", reviewJob.Draft.Prompt);
        Assert.Equal(JobKind.Review, reviewJob.Draft.Kind);
        Assert.False(reviewJob.Draft.PushBranch);
        Assert.Equal(["agent:codex"], reviewJob.Draft.RequiredCapabilities);
        Succeed(node, review, Verdict("redo"));
        service.Tick();
        service.Tick();
        var retry = await ReadRun(owner, run);
        Assert.Equal(4, retry["count"]!.GetValue<int>());
        var again = Latest(retry, 4, "work");
        Assert.NotEqual(first, again);
        Assert.Contains("negative boundary", store.GetJob(again)!.Draft.Prompt);
        Assert.Contains(Change, store.GetJob(again)!.Draft.Prompt);
        Submit(node, again);
        service.Tick();
        var passed = Latest(await ReadRun(owner, run), 4, "review");
        Succeed(node, passed, Verdict());
        service.Tick();
        var second = Latest(await ReadRun(owner, run), 5, "work");
        Assert.Contains(passed, store.GetJob(second)!.Draft.DependsOn);
        Assert.Contains("Accepted prerequisite #4", store.GetJob(second)!.Draft.Prompt);
        Assert.Contains(Change, store.GetJob(second)!.Draft.Prompt);
        Submit(node, second);
        service.Tick();
        Succeed(node, Latest(await ReadRun(owner, run), 5, "review"), Verdict());
        service.Tick();
        var gate = await ReadRun(owner, run);
        Assert.Equal("Needs review", gate["status"]!.ToString());
        Assert.Contains("Run clean tests.", Assert.Single(Batch(gate)["tasks"]!.AsArray())!["prompt"]!.ToString());
        Assert.Equal(6, Batch(gate)["history"]!.AsArray().Count);
        (await owner.PostAsync(approve, null)).EnsureSuccessStatusCode();
        var verification = Latest(await ReadRun(owner, run), null, "verify");
        Succeed(node, verification, Verdict("redo"));
        service.Tick();
        Assert.Equal("Needs review", (await ReadRun(owner, run))["status"]!.ToString());
        (await owner.PostAsync(approve, null)).EnsureSuccessStatusCode();
        var fixedBuild = Latest(await ReadRun(owner, run), null, "verify");
        Assert.NotEqual(verification, fixedBuild);
        Succeed(node, fixedBuild, Verdict());
        service.Tick();
        var done = await ReadRun(owner, run);
        Assert.Equal("Succeeded", done["status"]!.ToString());
        Assert.Equal(9, done["count"]!.GetValue<int>());
        var recent = Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Url))!)!;
        Assert.Equal(done["status"]!.ToString(), recent["status"]!.ToString());
        Assert.Equal(done["count"]!.GetValue<int>(), recent["count"]!.GetValue<int>());
    }

    // Traces to: L2-113 AC5. A concurrent push can advance the configured ref between jobs.
    [Fact]
    public async Task Quality_review_on_another_revision_requires_fresh_work_before_releasing_dependents()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(owner, QualityPlan("auto"));
        Succeed(node, JobId(run, 1), Graph((4, []), (5, [4])));
        service.Tick();
        var first = Latest(await ReadRun(owner, run), 4, "work");
        Submit(node, first);
        service.Tick();
        var review = Latest(await ReadRun(owner, run), 4, "review");
        Succeed(node, review, Verdict(commit: new string('f', 40)));
        service.Tick();
        service.Tick();
        var retry = await ReadRun(owner, run);
        var next = Latest(retry, 4, "work");
        Assert.NotEqual(first, next);
        Assert.Equal(4, retry["count"]!.GetValue<int>());
        var draft = store.GetJob(next)!.Draft;
        Assert.Equal("main", draft.Repository!.Ref);
        Assert.False(draft.PushBranch);
        Assert.Contains("revision", draft.Prompt);
        Assert.Contains(Change, draft.Prompt);
        Submit(node, next);
        service.Tick();
        var fresh = Latest(await ReadRun(owner, run), 4, "review");
        Assert.Contains(next, store.GetJob(fresh)!.Draft.DependsOn);
        Succeed(node, fresh, Verdict());
        service.Tick();
        var dependent = Latest(await ReadRun(owner, run), 5, "work");
        Assert.Contains(fresh, store.GetJob(dependent)!.Draft.DependsOn);
    }

    [Fact]
    public async Task Quality_evidence_is_verified_retries_are_bounded_and_independent_work_continues()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var run = await Start(owner, QualityPlan("auto"));
        Succeed(node, JobId(run, 1), Graph((4, []), (5, [4]), (6, [])));
        service.Tick();
        var active = await ReadRun(owner, run);
        Assert.Equal(3, active["count"]!.GetValue<int>());
        var independent = Latest(active, 6, "work");
        foreach (var artifact in new[] { null, "wrong", "wrong again" })
        {
            Submit(node, Latest(await ReadRun(owner, run), 4, "work"), artifact);
            service.Tick();
        }
        Assert.Equal(5, (await ReadRun(owner, run))["count"]!.GetValue<int>());
        Submit(node, independent);
        service.Tick();
        var reviewer = Latest(await ReadRun(owner, run), 6, "review");
        Succeed(node, reviewer, JsonSerializer.SerializeToElement(new { decision = "accept" }));
        service.Tick();
        var correcting = await ReadRun(owner, run);
        Assert.Equal(independent, Latest(correcting, 6, "work"));
        var reviewer2 = Latest(correcting, 6, "review");
        Assert.NotEqual(reviewer, reviewer2);
        Succeed(node, reviewer2, Verdict());
        service.Tick();
        var hold = await ReadRun(owner, run);
        Assert.Equal("Needs review", hold["status"]!.ToString());
        Assert.Contains("artifact", Assert.Single(Batch(hold)["tasks"]!.AsArray())!["prompt"]!.ToString());
        (await owner.PostAsync($"{Url}/{run["id"]}/tasks/1/approve", null)).EnsureSuccessStatusCode();
        var resumed = await ReadRun(owner, run);
        Assert.Equal(8, resumed["count"]!.GetValue<int>());
        node.Services.GetRequiredService<LocalLedger>().Record(new JobCancelled { JobId = Latest(resumed, 4, "work") });
        service.Tick();
        var stopped = await ReadRun(owner, run);
        Assert.Equal("Needs review", stopped["status"]!.ToString());
        Assert.Equal(8, stopped["count"]!.GetValue<int>());
        (await owner.PostAsync($"{Url}/{run["id"]}/tasks/1/dismiss", null)).EnsureSuccessStatusCode();
        Assert.Equal("Cancelled", (await ReadRun(owner, run))["status"]!.ToString());
    }

    [Fact]
    public async Task Quality_work_requires_a_checkout_and_never_publishes_before_review()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var request = QualityPlan();
        var card = request["definition"]!["cards"]![0]!;
        card["pushBranch"] = true;
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, request)).StatusCode);
        card["pushBranch"] = false;
        card["repository"] = null;
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, request)).StatusCode);
    }

    [Fact]
    public async Task Quality_checks_resume_after_restart_and_preserve_all_111_submissions()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-review-");
        try
        {
            JsonObject run;
            Guid first;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                run = await Start(owner, QualityPlan("auto"));
                Succeed(node, JobId(run, 1), Graph(Enumerable.Range(1, 111).Select(i => (i, i == 1 ? Array.Empty<int>() : [1])).ToArray()));
                node.Services.GetRequiredService<WorkflowService>().Tick();
                first = Latest(await ReadRun(owner, run), 1, "work");
                Submit(node, first);
            }
            await using (var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await restarted.CreateSessionClientAsync();
                var service = restarted.Services.GetRequiredService<WorkflowService>();
                service.Tick();
                service.Tick();
                var active = await ReadRun(owner, run);
                Assert.Equal(3, active["count"]!.GetValue<int>());
                Assert.Equal(first, Latest(active, 1, "work"));
                Succeed(restarted, Latest(active, 1, "review"), Verdict());
                service.Tick();
                var open = await ReadRun(owner, run);
                Assert.Equal(113, open["count"]!.GetValue<int>());
                for (var i = 2; i <= 111; i++) Submit(restarted, Latest(open, i, "work"));
                service.Tick();
                var reviews = await ReadRun(owner, run);
                Assert.Equal(223, reviews["count"]!.GetValue<int>());
                for (var i = 2; i <= 111; i++) Succeed(restarted, Latest(reviews, i, "review"), Verdict());
                service.Tick();
            }
            await using var last = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await last.CreateSessionClientAsync();
            last.Services.GetRequiredService<WorkflowService>().Tick();
            var checkpoint = await ReadRun(client, run);
            Assert.Equal("Needs review", checkpoint["status"]!.ToString());
            Assert.Equal(222, Batch(checkpoint)["history"]!.AsArray().Count);
            var approve = $"{Url}/{run["id"]}/tasks/1/approve";
            (await client.PostAsync(approve, null)).EnsureSuccessStatusCode();
            var detail = await ReadRun(client, run);
            var final = Latest(detail, null, "verify");
            Assert.Equal(224, detail["count"]!.GetValue<int>());
            Assert.True(last.Services.GetRequiredService<LedgerStore>().GetJob(final)!.Draft.DependsOn.Count <= JobDraftParser.MaxDependencies);
        }
        finally { dir.Delete(true); }
    }
}
