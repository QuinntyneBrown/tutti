// Traces to: L2-336 AC1–4
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public class ReportRestartTests
{
    private static readonly FactoryMembership Factory = new(Guid.NewGuid(), "Studio", new byte[32]);
    private static WorkflowRun Start(TestNode node) => node.Services.GetRequiredService<WorkflowService>().Start(
        new(Guid.NewGuid(), new("Build", [new(1, 0, 0, "Build", "Original prompt", []),
            new(2, 0, 0, "Verify", "Verify prompt", [1])])));
    private static string PathFor(Guid run) => $"/api/workflows/{run}/restart";
    private static async Task<JsonObject> Restart(HttpClient client, Guid run, Guid requestId, string message)
    {
        var response = await client.PostAsJsonAsync(PathFor(run), new { requestId, message });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    private static async Task<JsonObject> Controls(HttpClient client, Guid run)
    {
        var cards = (await client.GetFromJsonAsync<JsonArray>("/api/workflows/report-cards?controls=true"))!;
        return cards.Single(c => (Guid)c!["runId"]! == run)!["controls"]!.AsObject();
    }

    private static void Complete(TestNode node, Guid id, bool success)
    {
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId,
            Outcome = success ? JobOutcome.Succeeded : JobOutcome.Failed });
        node.Services.GetRequiredService<WorkflowService>().Tick();
    }

    [Fact]
    public async Task Successful_local_message_releases_original_graph_exactly_once()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var run = node.Services.GetRequiredService<WorkflowService>().Start(new(Guid.NewGuid(),
            new("Build", [new(1, 0, 0, "Build", "Original {{input}}", []),
                new(2, 0, 0, "Verify", "Verify prompt", [1])], [new("input")]), [new("input", "prompt")]));
        var key = Guid.NewGuid();
        var response = await Restart(client, run.Id, key, "Check the inputs");
        var job = (Guid)response["jobId"]!;
        var jobs = node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal(JobStatus.Cancelled, jobs.GetJob(run.Jobs[0].JobId)!.Status);
        Assert.True(jobs.GetJob(job)!.Draft.LocalOnly);
        Assert.Contains("Check the inputs", jobs.GetJob(job)!.Draft.Prompt);
        Assert.DoesNotContain("Check the inputs", await client.GetStringAsync("/api/workflows/report-cards?controls=true"));
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        Assert.Single(runs.Recent());
        Complete(node, job, true);
        var again = await Restart(client, run.Id, key, "Check the inputs");
        var replay = runs.Get((Guid)again["replacement"]!)!;
        Assert.Equal("Original prompt", replay.Definition.Cards[0].Prompt);
        Assert.Equal("Original {{input}}", replay.Source!.Cards[0].Prompt);
        Assert.Equal(JobStatus.Blocked, jobs.GetJob(replay.Jobs[1].JobId)!.Status);
        Assert.Equal(2, runs.Recent().Count);
    }

    [Fact]
    public async Task Tutti_requires_a_newer_running_version_even_after_process_restart()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-restart-");
        try
        {
            Guid run;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                run = Start(node).Id;
                var result = await Restart(client, run, Guid.NewGuid(), "Create issues and implement fixes in tutti");
                var job = (Guid)result["jobId"]!;
                Assert.EndsWith("/tutti", node.Services.GetRequiredService<LedgerStore>().GetJob(job)!.Draft.Repository!.Url);
                Complete(node, job, true);
                Assert.Equal("Waiting", (string?)(await Controls(client, run))["restart"]!["state"]);
            }
            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var next = await restarted.CreateSessionClientAsync();
            var service = restarted.Services.GetRequiredService<WorkflowService>();
            service.Tick();
            Assert.Equal("Waiting", (string?)(await Controls(next, run))["restart"]!["state"]);
            // Emulate an upgrade by moving the persisted pre-deployment version below this test binary.
            using var db = restarted.Services.GetRequiredService<NodeDatabase>().Open();
            NodeDatabase.Execute(db, "UPDATE workflow_restarts SET baseline='0.0.0'");
            service.Tick();
            service.Tick();
            Assert.Equal("Restarted", (string?)(await Controls(next, run))["restart"]!["state"]);
            Assert.Equal(2, restarted.Services.GetRequiredService<WorkflowStore>().Recent().Count);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Failure_or_cancellation_never_releases_the_graph()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var run = Start(node);
        var first = await Restart(client, run.Id, Guid.NewGuid(), "Fix inputs");
        Complete(node, (Guid)first["jobId"]!, false);
        Assert.Equal("Failed", (string?)(await Controls(client, run.Id))["restart"]!["state"]);
        var key = Guid.NewGuid();
        var second = await Restart(client, run.Id, key, "Retry the repair");
        (await client.PostAsync(PathFor(run.Id) + "/" + key + "/cancel", null)).EnsureSuccessStatusCode();
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Equal(JobStatus.Cancelled, node.Services.GetRequiredService<LedgerStore>().GetJob((Guid)second["jobId"]!)!.Status);
        Assert.Single(node.Services.GetRequiredService<WorkflowStore>().Recent());
    }

    [Fact]
    public async Task Blank_restart_waits_for_running_worker_and_rejects_a_concurrent_restart()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var run = Start(node);
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var job = run.Jobs[0].JobId;
        // Only the remote worker can acknowledge this stop. The local worker would cancel immediately.
        ledger.Record(new JobClaimed { JobId = job, Node = Guid.NewGuid() });
        var first = await Restart(client, run.Id, Guid.NewGuid(), "  ");
        Assert.Equal("Stopping", (string?)first["state"]);
        Assert.True(node.Services.GetRequiredService<LedgerStore>().GetJob(job)!.CancelRequested);
        var conflict = await client.PostAsJsonAsync(PathFor(run.Id), new { requestId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Single(node.Services.GetRequiredService<WorkflowStore>().Recent());
        ledger.Record(new JobCancelled { JobId = job });
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var state = (await Controls(client, run.Id))["restart"]!;
        Assert.Equal("Restarted", (string?)state["state"]);
        Assert.Null(state["jobId"]);
        Assert.NotNull(state["replacement"]);
    }

    [Fact]
    public async Task Cancelling_and_resuming_one_step_replaces_only_the_affected_work()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var run = Start(node);
        var job = run.Jobs[0].JobId;
        var jobs = (await Controls(client, run.Id))["jobs"]!.AsArray();
        Assert.True((bool)jobs.Single(j => (Guid)j!["id"]! == job)!["canCancel"]!);
        (await client.PostAsync($"/api/jobs/{job}/cancel", null)).EnsureSuccessStatusCode();
        jobs = (await Controls(client, run.Id))["jobs"]!.AsArray();
        Assert.True((bool)jobs.Single(j => (Guid)j!["id"]! == job)!["canRestart"]!);
        (await client.PostAsJsonAsync($"/api/workflows/{run.Id}/resume", new { steps = new[] { new { jobId = job } } })).EnsureSuccessStatusCode();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        Assert.NotEqual(job, store.Get(run.Id)!.Jobs[0].JobId);
        Assert.Single(store.Recent());
    }
}
