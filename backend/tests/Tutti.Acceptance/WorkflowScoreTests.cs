// Traces to: L2-269
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class WorkflowScoreTests
{
    private const string Url = "/api/workflows";

    // AC1, AC2: a run nobody touched has no interventions, and its drawn pause is listed apart.
    [Fact]
    public async Task A_finished_run_shows_its_work_and_lists_a_drawn_pause_apart()
    {
        await using var node = await WorkingNode.StartAsync();
        var client = node.Client;
        var pause = Card(2, 1);
        pause["kind"] = "pause";
        var run = await node.RunAsync(Card(1), pause, Card(3, 2));
        await node.UntilAsync(run, "Paused");
        (await client.PostAsync($"{Url}/{run}/pauses/2/continue", null)).EnsureSuccessStatusCode();
        await node.UntilAsync(run, "Succeeded");

        var score = (await client.GetFromJsonAsync<JsonObject>($"{Url}/{run}/score"))!;
        Assert.Equal(2, score["jobsCompleted"]!.GetValue<int>());
        Assert.Equal(0, score["interventions"]!.GetValue<int>());
        Assert.Null(score["jobsPerIntervention"]);
        Assert.Equal(1, score["drawnPauses"]!.GetValue<int>());
        Assert.False(score["estimated"]!.GetValue<bool>());
        Assert.True(score["finished"]!.GetValue<bool>());
        var (wall, agent, waiting) = (score["elapsedMs"]!.GetValue<long>(), score["agentMs"]!.GetValue<long>(), score["waitingMs"]!.GetValue<long>());
        Assert.True(wall > 0 && agent >= 0 && waiting >= 0 && waiting <= wall);
    }

    // AC2, AC3, AC4: retrying a job of the run and starting the same workflow again each count once.
    [Fact]
    public async Task Retrying_a_job_and_restarting_a_failed_run_each_count_as_an_intervention()
    {
        await using var node = await WorkingNode.StartAsync();
        var client = node.Client;
        node.Agent.Script = Answers("TUTTI_FAILED\nMissing template");
        var run = await node.RunAsync(Card(1), Card(2, 1));
        await node.UntilAsync(run, "Failed");
        var detail = (await client.GetFromJsonAsync<JsonObject>($"{Url}/{run}"))!;
        var job = detail["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == 1)!["jobId"]!.GetValue<Guid>();
        Assert.Equal("reported-blocker", node.Ledger.GetJob(job)!.Cause);

        node.Agent.Script = Answers("TUTTI_OK\ndone");
        (await client.PostAsync($"/api/jobs/{job}/retry", null)).EnsureSuccessStatusCode();
        var again = await node.RunAsync(Card(1), Card(2, 1));
        await node.UntilAsync(again, "Succeeded");

        var score = (await client.GetFromJsonAsync<JsonObject>($"{Url}/{run}/score"))!;
        Assert.Equal(2, score["interventions"]!.GetValue<int>());
        Assert.Equal(1, score["causes"]!["reported-blocker"]!.GetValue<int>());
        Assert.Equal(1, score["causes"]!["cancelled"]!.GetValue<int>());

        var total = (await client.GetFromJsonAsync<JsonObject>($"{Url}/score?days=7"))!;
        Assert.Equal(2, total["runs"]!.AsArray().Count);
        Assert.Equal(2, total["jobsCompleted"]!.GetValue<int>());
        Assert.Equal(2, total["interventions"]!.GetValue<int>());
        Assert.Equal(1, total["jobsPerIntervention"]!.GetValue<double>());
        var file = await client.GetAsync($"{Url}/score?days=30&download=true");
        Assert.Equal("attachment", file.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await client.GetAsync($"{Url}/score?days=3")).StatusCode);
    }

    // AC2: signing an agent in again counts once, when the agent next works.
    [Fact]
    public async Task An_agent_that_works_again_after_a_sign_in_failure_counts_as_an_intervention()
    {
        await using var node = await WorkingNode.StartAsync(agents: "codex");
        var client = node.Client;
        var signedIn = false;
        node.Agent.Script = (request, token) => signedIn ? Answers("TUTTI_OK\ndone")(request, token)
            : Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["Error: not logged in"], new AgentRunResult(1, false)));
        var first = await node.RunAsync(Card(1));
        var agents = node.Agents;
        await node.EventuallyAsync(() => agents.StatusOf("codex") is { Reason: "signed-out" });
        signedIn = true;
        await agents.ProbeAllAsync(CancellationToken.None);
        var second = await node.RunAsync(Card(1), Card(2)); // another workflow, so it doesn't count as a restart
        await node.UntilAsync(second, "Succeeded");
        var total = (await client.GetFromJsonAsync<JsonObject>($"{Url}/score?days=7"))!;
        Assert.Equal(1, total["interventions"]!.GetValue<int>());
        Assert.NotEqual(first, second);
    }

    // AC4: a run from before interventions were recorded says so.
    [Fact]
    public async Task A_run_from_before_this_version_is_marked_estimated()
    {
        await using var node = await WorkingNode.StartAsync();
        var client = node.Client;
        var run = await node.RunAsync(Card(1));
        await node.UntilAsync(run, "Succeeded");
        using (var db = node.Node.Services.GetRequiredService<NodeDatabase>().Open())
            NodeDatabase.Execute(db, "UPDATE workflow_runs SET scored = 0;");
        Assert.True((await client.GetFromJsonAsync<JsonObject>($"{Url}/{run}/score"))!["estimated"]!.GetValue<bool>());
        Assert.Equal(1, (await client.GetFromJsonAsync<JsonObject>($"{Url}/score?days=7"))!["estimatedRuns"]!.GetValue<int>());
    }

    // AC3: causes for jobs that ended before causes were recorded.
    [Theory]
    [InlineData("Timed out after 60 s", null, "timed-out")]
    [InlineData("Interrupted by node restart", null, "interrupted")]
    [InlineData("Lease expired", null, "interrupted")]
    [InlineData("The agent wrote no output", 0, "output-rejected")]
    [InlineData("The output is not valid JSON: x", 0, "output-rejected")]
    [InlineData("Segmentation fault", 139, "agent-error")]
    [InlineData("Something odd", null, "unknown")]
    public void Older_failures_get_a_cause_from_their_summary(string summary, int? exit, string cause) =>
        Assert.Equal(cause, FailureCauses.Of(new JobState
        {
            Status = JobStatus.Failed, Result = new JobResult(summary, exit, null, null),
        }));
}
