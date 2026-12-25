// Traces to: L2-278
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private static readonly string Merged = new('b', 40);

    private static JsonObject MergingPlan(string repository = "https://github.com/acme/app.git", string branch = "main")
    {
        var request = QualityPlan("auto");
        request["definition"]!["cards"]![0]!["repository"] = new JsonObject { ["url"] = repository, ["ref"] = branch };
        request["definition"]!["unattended"] = new JsonObject { ["integrate"] = true };
        return request;
    }

    /// <summary>What the worker of a merge records once it verified the push on the remote.</summary>
    private static void Merge(TestNode node, Guid id, string commit) => End(node, id, JobOutcome.Succeeded, "Merged.", null, commit);

    private static void End(TestNode node, Guid id, JobOutcome outcome, string summary, string? cause, string? commit = null)
    {
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = outcome, ExitCode = 0, Summary = summary, Cause = cause,
            Branch = commit is null ? null : "main", HeadCommit = commit });
    }

    private static JsonNode[] Steps(JsonObject run, string step) =>
        [.. (Batch(run)["history"] ?? Batch(run)["tasks"])!.AsArray().Where(t => t!["check"]!["step"]!.ToString() == step).Select(t => t!)];

    private static async Task Accept(HttpClient owner, TestNode node, JsonObject run, int issue)
    {
        var service = node.Services.GetRequiredService<WorkflowService>();
        Submit(node, Latest(await ReadRun(owner, run), issue, "work"));
        service.Tick();
        Succeed(node, Latest(await ReadRun(owner, run), issue, "review"), Verdict());
        service.Tick();
    }

    // AC1, AC2, AC4, AC5
    [Fact]
    public async Task Accepted_changes_are_merged_one_at_a_time_before_the_issues_that_need_them()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(owner, MergingPlan());
        Succeed(node, JobId(run, 1), Graph((4, []), (5, [4]), (6, []), (7, [])));
        service.Tick();
        await Accept(owner, node, run, 4);
        var merge = store.GetJob(Latest(await ReadRun(owner, run), 4, "integrate"))!;
        Assert.Equal(("Merge Issue 4", JobKind.Implement, "main"), (merge.Draft.Title, merge.Draft.Kind, merge.Draft.Repository!.Ref));
        Assert.Contains(Change, merge.Draft.Prompt);
        Assert.Contains("only when every check passed", merge.Draft.Prompt);
        Assert.Contains($"\nMark: Tutti-Change: {Latest(await ReadRun(owner, run), 4, "work")}\n", merge.Draft.Prompt);
        Assert.Equal(["agent:codex", "tool:git", "git:publish"], merge.Draft.RequiredCapabilities);
        Assert.Contains("checkpoints", merge.Draft.Output!.Schema!.Value.ToString());

        // Review and work go on, but the second merge waits for the first and the dependent waits for its prerequisite.
        await Accept(owner, node, run, 6);
        service.Tick();
        var active = await ReadRun(owner, run);
        Assert.Single(Steps(active, "integrate"));
        Assert.Equal(3, Steps(active, "work").Length);
        var notice = Assert.Single((await owner.GetFromJsonAsync<JsonArray>($"{Url}/{run["id"]}/notices"))!)!;
        Assert.Equal(("integrating", "main", 4), (notice["kind"]!.ToString(), notice["branch"]!.ToString(), notice["total"]!.GetValue<int>()));

        Merge(node, merge.JobId, Merged);
        service.Tick();
        service.Tick();
        active = await ReadRun(owner, run);
        Assert.Equal(Merged, Steps(active, "integrate")[0]["check"]!["commit"]!.ToString());
        Assert.Equal(2, Steps(active, "integrate").Length);
        var dependent = store.GetJob(Latest(active, 5, "work"))!;
        Assert.Contains(merge.JobId, dependent.Draft.DependsOn);
        Assert.Contains($"Issue #4 is on the target branch as commit {Merged}", dependent.Draft.Prompt);
        Assert.DoesNotContain(Change, dependent.Draft.Prompt);

        Merge(node, Latest(active, 6, "integrate"), new('c', 40));
        service.Tick();
        foreach (var issue in new[] { 5, 7 })
        {
            await Accept(owner, node, run, issue);
            Merge(node, Latest(await ReadRun(owner, run), issue, "integrate"), new('d', 40));
            service.Tick();
        }
        var final = await ReadRun(owner, run);
        Assert.Equal("Needs review", final["status"]!.ToString()); // the final check is still the owner's to release
        Assert.Contains("All accepted changes are on the target branch.", Batch(final)["tasks"]![0]!["prompt"]!.ToString());
    }

    // AC3, AC5
    [Fact]
    public async Task A_conflict_returns_to_the_author_and_a_lost_answer_does_not_merge_twice()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-merge-");
        try
        {
            JsonObject run;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var service = node.Services.GetRequiredService<WorkflowService>();
                run = await Start(owner, MergingPlan());
                Succeed(node, JobId(run, 1), Graph((4, []), (5, [])));
                service.Tick();
                await Accept(owner, node, run, 4);
                End(node, Latest(await ReadRun(owner, run), 4, "integrate"), JobOutcome.Failed, "Conflict in src/add.ts.", FailureCauses.ReportedBlocker);
                service.Tick();
                var again = node.Services.GetRequiredService<LedgerStore>().GetJob(Latest(await ReadRun(owner, run), 4, "work"))!;
                Assert.StartsWith("Retry 2", again.Draft.Title);
                Assert.Contains("Conflict in src/add.ts.", again.Draft.Prompt);
                await Accept(owner, node, run, 4);
                // The agent broke down before it pushed: only the merge is tried again.
                var first = Latest(await ReadRun(owner, run), 4, "integrate");
                End(node, first, JobOutcome.Failed, "Crashed.", FailureCauses.AgentError);
                service.Tick();
                Assert.Equal(2, Steps(await ReadRun(owner, run), "work").Count(t => t["id"]!.GetValue<int>() == 4));
                // This one pushed, but its answer was refused.
                End(node, Latest(await ReadRun(owner, run), 4, "integrate"), JobOutcome.Failed, "Not JSON.", FailureCauses.OutputRejected, Merged);
            }
            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await restarted.CreateSessionClientAsync();
            for (var i = 0; i < 3; i++) restarted.Services.GetRequiredService<WorkflowService>().Tick();
            var steps = Steps(await ReadRun(client, run), "integrate");
            Assert.Equal(3, steps.Length);
            Assert.Equal((Merged, "integrated"), (steps[2]["check"]!["commit"]!.ToString(), steps[2]["check"]!["outcome"]!.ToString()));
        }
        finally { dir.Delete(true); }
    }

    // L2-284 AC4: another merge moves the branch between the work and its review.
    [Fact]
    public async Task A_review_checks_out_the_commit_it_is_about()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(owner, MergingPlan());
        Succeed(node, JobId(run, 1), Graph((4, [])));
        service.Tick();
        Submit(node, Latest(await ReadRun(owner, run), 4, "work"));
        service.Tick();
        var review = Latest(await ReadRun(owner, run), 4, "review");
        Assert.Equal(BaseCommit, store.GetJob(review)!.Draft.Repository!.Ref);
        // The commit was never pushed, for example.
        End(node, review, JobOutcome.Failed, "Checkout failed.", FailureCauses.Checkout);
        service.Tick();
        Assert.Equal("main", store.GetJob(Latest(await ReadRun(owner, run), 4, "review"))!.Draft.Repository!.Ref);
    }

    /// <summary>A peer that was out of reach claimed the job before this computer did, and its result arrives now.</summary>
    private static void EarlierResult(TestNode node, Guid id, string change)
    {
        var store = node.Services.GetRequiredService<LedgerStore>();
        var (peer, at) = (Guid.NewGuid(), store.EventsFor(id).OfType<JobClaimed>().First().Timestamp - 10);
        store.AppendAll([
            new JobClaimed { JobId = id, Node = peer, Origin = peer, Sequence = 1, Timestamp = at },
            new JobStarted { JobId = id, Node = peer, Origin = peer, Sequence = 2, Timestamp = at + 1 },
            new JobCompleted
            {
                JobId = id, Node = peer, Origin = peer, Sequence = 3, Timestamp = at + 2, Outcome = JobOutcome.Succeeded, ExitCode = 0,
                Output = JsonSerializer.SerializeToElement(new { commit = BaseCommit, summary = "Implemented addition.", checks = "node --test passed 12 cases", change }),
                Artifacts = [Tutti.Node.Jobs.ArtifactInfo.Describe(Guid.NewGuid(), "work.patch", System.Text.Encoding.UTF8.GetBytes(change))],
            }]);
    }

    // L2-284 AC4
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_change_that_replaced_the_reviewed_one_is_reviewed_before_it_is_merged(bool whileReviewed)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(owner, MergingPlan());
        Succeed(node, JobId(run, 1), Graph((3, []), (4, [])));
        service.Tick();
        await Accept(owner, node, run, 3); // its merge goes first
        var work = Latest(await ReadRun(owner, run), 4, "work");
        Submit(node, work);
        service.Tick();
        const string other = "export const add = (a, b) => b + a;\n";
        var first = Latest(await ReadRun(owner, run), 4, "review");
        if (whileReviewed) EarlierResult(node, work, other);
        Succeed(node, first, Verdict());
        service.Tick();
        if (!whileReviewed) EarlierResult(node, work, other);
        Merge(node, Latest(await ReadRun(owner, run), 3, "integrate"), Merged);
        service.Tick();
        service.Tick();
        var now = await ReadRun(owner, run);
        Assert.Single(Steps(now, "integrate"));
        var second = Latest(now, 4, "review");
        Assert.NotEqual(first, second);
        Assert.Contains(other, store.GetJob(second)!.Draft.Prompt);
        Assert.Single(Steps(now, "work").Where(t => t["id"]!.GetValue<int>() == 4));
        Succeed(node, second, Verdict());
        service.Tick();
        service.Tick();
        Assert.Contains(other, store.GetJob(Latest(await ReadRun(owner, run), 4, "integrate"))!.Draft.Prompt);
    }

    // AC2: two runs, one branch
    [Fact]
    public async Task Runs_on_the_same_branch_take_turns()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var runs = new List<JsonObject>();
        foreach (var url in new[] { "https://github.com/acme/app.git", "git@github.com:acme/app", "https://github.com/acme/other" })
        {
            var run = await Start(owner, MergingPlan(url));
            runs.Add(run);
            Succeed(node, JobId(run, 1), Graph((4, [])));
            service.Tick();
            await Accept(owner, node, run, 4);
        }
        var merges = await Task.WhenAll(runs.Select(async r => Steps(await ReadRun(owner, r), "integrate").Length));
        Assert.Equal([1, 0, 1], merges);
        Assert.Equal("Queued", (await ReadRun(owner, runs[1]))["status"]!.ToString());
        Merge(node, Latest(await ReadRun(owner, runs[0]), 4, "integrate"), Merged);
        service.Tick();
        service.Tick();
        Assert.Single(Steps(await ReadRun(owner, runs[1]), "integrate"));
    }

    // AC6
    [Theory]
    [InlineData("https://example.org/repo.git", "main", "GitHub repository")]
    [InlineData("https://github.com/acme/app", BaseCommit, "branch instead of a revision")]
    public async Task Merging_needs_a_branch_on_GitHub(string url, string branch, string message)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var refused = await owner.PostAsJsonAsync(Url, MergingPlan(url, branch));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains(message, await refused.Content.ReadAsStringAsync());
        // The choice travels with a file.
        var file = await owner.PostAsJsonAsync($"{Url}/download", MergingPlan()["definition"]);
        var draft = await owner.PostAsync($"{Url}/upload", new StringContent(await file.Content.ReadAsStringAsync(), System.Text.Encoding.UTF8, "application/json"));
        Assert.True((await draft.Content.ReadFromJsonAsync<JsonObject>())!["unattended"]!["integrate"]!.GetValue<bool>());
        var plain = Request(Card(1));
        plain["definition"]!["unattended"] = new JsonObject { ["integrate"] = true };
        Assert.Contains("reviewed task list", await (await owner.PostAsJsonAsync(Url, plain)).Content.ReadAsStringAsync());
    }
}
