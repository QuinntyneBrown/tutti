// Traces to: L2-093 AC7–10
using System.Net.Http.Json;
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
    private static JsonObject Planner(string mode = "auto")
    {
        var card = Generator(mode);
        card["prompt"] = "@issue-graph\r\nRead issues.\r\n@each-issue\r\nRun checks.";
        card["repository"] = new JsonObject { ["url"] = "https://example.org/repo.git", ["ref"] = "main" };
        var request = Request(card);
        request["definition"]!["requiredAgent"] = "codex";
        return request;
    }

    private static JsonElement Graph(params (int Id, int[] After)[] tasks) =>
        JsonSerializer.SerializeToElement(new { tasks = tasks.Select(t => new
        {
            id = t.Id, after = t.After, title = $"Issue {t.Id}", kind = "implement", prompt = $"Build {t.Id}."
        }) });

    [Theory]
    [InlineData("auto")]
    [InlineData("review")]
    public async Task IssueGraph_queues_ready_roots_and_releases_only_the_dependents_that_are_ready(string mode)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(client, Planner(mode));
        var parent = JobId(run, 1);
        var graph = Graph((50, [21, 22]), (21, [4]), (22, [4]), (4, []), (60, []));
        var draft = store.GetJob(parent)!.Draft;
        Assert.Empty(OutputSchemas.Check(graph, draft.Output!.Schema!.Value));
        Succeed(node, parent, graph);
        service.Tick();
        if (mode == "review")
        {
            var stored = await ReadRun(client, run);
            Assert.Equal("Review", Batch(stored)["state"]!.ToString());
            Assert.Equal(1, stored["count"]!.GetValue<int>());
            var approval = $"{Url}/{run["id"]}/tasks/1/approve";
            (await client.PostAsync(approval, null)).EnsureSuccessStatusCode();
            (await client.PostAsync(approval, null)).EnsureSuccessStatusCode();
        }
        service.Tick();
        var detail = await ReadRun(client, run);
        Assert.Equal(6, detail["count"]!.GetValue<int>());
        var tasks = Batch(detail)["tasks"]!.AsArray()
            .ToDictionary(n => n!["id"]!.GetValue<int>(), n => Guid.Parse(n!["jobId"]!.ToString()));
        JobState Job(int id) => store.GetJob(tasks[id])!;
        Assert.Equal(JobStatus.Queued, Job(4).Status);
        Assert.Equal(JobStatus.Queued, Job(60).Status);
        Assert.Equal(JobStatus.Blocked, Job(21).Status);
        Assert.Equal([parent, tasks[21], tasks[22]], Job(50).Draft.DependsOn);
        Assert.Equal(draft.Repository, Job(50).Draft.Repository);
        Assert.Equal(["agent:codex"], Job(50).Draft.RequiredCapabilities);
        Assert.Equal("Build 50.\n\nRun checks.", Job(50).Draft.Prompt);
        Succeed(node, tasks[4]);
        Assert.Equal(JobStatus.Queued, Job(21).Status);
        Assert.Equal(JobStatus.Queued, Job(22).Status);
        Succeed(node, tasks[22]);
        Assert.Equal(JobStatus.Blocked, Job(50).Status);
        Succeed(node, tasks[21]);
        Assert.Equal(JobStatus.Queued, Job(50).Status);
        Assert.Equal(JobStatus.Queued, Job(60).Status);
    }

    [Fact]
    public async Task IssueGraph_supports_a_large_backlog_and_rejects_malformed_batches_atomically()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        foreach (var subject in new[] {
            Graph((1,[1])), Graph((1,[2])), Graph((1,[]),(1,[])), Graph((1,[]),(2,[1,1])),
            Graph((1,[2]),(2,[3]),(3,[1])), Graph((0,[])), Graph((1,[]),(2,[.. Enumerable.Range(5,32)])),
            Graph(Enumerable.Range(1,257).Select(i => (i, Array.Empty<int>())).ToArray()),
            JsonSerializer.Deserialize<JsonElement>("""{"tasks":[{"id":1,"after":[],"kind":"implement","title":"Test","prompt":"go","pushBranch":true}]}"""),
            Tasks(2)
        })
        {
            var run = await Start(client, Planner());
            Succeed(node, JobId(run, 1), subject);
            service.Tick();
            var detail = await ReadRun(client, run);
            Assert.Equal("Failed", detail["status"]!.ToString());
            Assert.Equal(1, detail["count"]!.GetValue<int>());
        }
        var large = await Start(client, Planner());
        Succeed(node, JobId(large,1), Graph(Enumerable.Range(1,111).Select(i => (i, i > 1 ? new[] { 1 } : [])).ToArray()));
        service.Tick();
        var final = await ReadRun(client, large);
        Assert.Equal(112, final["count"]!.GetValue<int>());
        Assert.Equal(110, Batch(final)["tasks"]!.AsArray().Count(t => t!["status"]!.ToString() == "Blocked"));
    }

    [Fact]
    public async Task IssueGraph_stops_a_failed_branch_without_cancelling_other_work()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var run = await Start(client, Planner());
        Succeed(node, JobId(run, 1), Graph((4, []), (5, [4]), (6, [5]), (7, [])));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var tasks = Batch(await ReadRun(client, run))["tasks"]!.AsArray()
            .ToDictionary(n => n!["id"]!.GetValue<int>(), n => Guid.Parse(n!["jobId"]!.ToString()));
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = tasks[4], Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = tasks[4], Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = tasks[4], Node = ledger.NodeId, Outcome = JobOutcome.Failed, ExitCode = 1 });
        var store = node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal(JobStatus.Failed, store.GetJob(tasks[4])!.Status);
        Assert.Equal(JobStatus.Cancelled, store.GetJob(tasks[5])!.Status);
        Assert.Equal(JobStatus.Cancelled, store.GetJob(tasks[6])!.Status);
        Assert.Equal(JobStatus.Queued, store.GetJob(tasks[7])!.Status);
    }

    [Fact]
    public async Task IssueGraph_applies_the_byte_limit_after_expanding_instructions()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var request = Planner();
        request["definition"]!["cards"]![0]!["prompt"] = "@issue-graph\n@each-issue\n" + new string('é', 2000);
        var run = await Start(client, request);
        Succeed(node, JobId(run, 1), Graph(Enumerable.Range(1, 80).Select(i => (i, Array.Empty<int>())).ToArray()));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var detail = await ReadRun(client, run);
        Assert.Equal("Failed", detail["status"]!.ToString());
        Assert.Equal(1, detail["count"]!.GetValue<int>());
    }
}
