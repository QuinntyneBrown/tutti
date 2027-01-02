// Traces to: L2-355
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>An evaluator that hangs, crashes or meets a limit doesn't block the job or cost it its finished work (L2-355).</summary>
public sealed class EvaluatorRecoveryTests
{
    private const string Said = """{"type":"assistant","message":{"id":"m1","content":[{"type":"text","text":"Looking."}]}}""";
    private const string Pass = """[{"criterion":0,"outcome":"pass","evidence":"Checked the export."}]""";
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(10);

    private static AgentRunResult Decide(AgentRunRequest request, string decision = Pass)
    {
        File.WriteAllText(request.Environment!["TUTTI_EVALUATION_FILE"]!, decision);
        return new AgentRunResult(0, false);
    }

    private static async Task<Guid> SubmitAsync(WorkingNode node)
    {
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { title = "Check", prompt = "Check the export." });
        Assert.True(response.IsSuccessStatusCode);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
    }

    // AC1
    [Fact]
    public async Task An_evaluator_that_hangs_is_stopped_and_the_work_is_evaluated_again()
    {
        await using var node = await StartAsync();
        var stopped = 0;
        node.Agent.EvaluateStreaming = async (request, write, ct) =>
        {
            if (node.Agent.Evaluations.Count > 1) return Decide(request);
            await write(Said);
            try { await Task.Delay(Timeout.Infinite, ct); }
            finally { Interlocked.Increment(ref stopped); }
            return new AgentRunResult(0, false);
        };
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Agent.Evaluations.Count == 1);
        for (var i = 0; i < 84; i++) { node.Time.Advance(Step); await Task.Delay(4); } // 14 min
        Assert.Equal(0, Volatile.Read(ref stopped));

        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);

        Assert.Equal((1, 2, 1), (stopped, node.Agent.Evaluations.Count, node.Agent.Runs.Count));
        Assert.Equal(0, node.Ledger.GetJob(id)!.AttemptCount);
    }

    // AC2
    [Theory]
    [InlineData("crash")]
    [InlineData("silent")]
    [InlineData("unreadable")]
    [InlineData("incomplete")]
    public async Task An_evaluator_without_a_usable_decision_is_asked_again(string problem)
    {
        await using var node = await StartAsync();
        node.Agent.EvaluateStreaming = (request, _, _) => Task.FromResult(node.Agent.Evaluations.Count > 2 ? Decide(request) : problem switch
        {
            "crash" => new AgentRunResult(1, false),
            "silent" => new AgentRunResult(0, false),
            "unreadable" => Decide(request, "Looks good"),
            _ => Decide(request, "[]"),
        });
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);
        Assert.Equal((3, 1), (node.Agent.Evaluations.Count, node.Agent.Runs.Count));
        Assert.Equal(0, node.Ledger.GetJob(id)!.AttemptCount);
        if (problem == "incomplete")
            Assert.Contains("Provide one evidenced decision per criterion.", string.Join("\n", node.Agent.Evaluations.Last().Arguments));
    }

    // AC3
    [Fact]
    public async Task After_three_evaluations_without_a_decision_the_job_is_tried_again()
    {
        await using var node = await StartAsync();
        node.Agent.EvaluateStreaming = (request, _, _) =>
            Task.FromResult(node.Agent.Evaluations.Count > 3 ? Decide(request) : new AgentRunResult(1, false));
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.LastAttempt is not null);
        Assert.Equal((3, 1), (node.Agent.Evaluations.Count, node.Ledger.GetJob(id)!.AttemptCount));
        Assert.Equal("evaluation", node.Ledger.GetJob(id)!.LastAttempt!.Cause);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);
    }

    // AC4
    [Theory]
    [InlineData("You've hit your session limit · resets in 3h", "usage-limit")]
    [InlineData("Not logged in", "sign-in")]
    public async Task An_evaluator_that_cannot_work_suspends_its_agent_and_uses_no_attempt(string says, string cause)
    {
        await using var node = await StartAsync();
        node.Agent.EvaluateStreaming = async (request, write, _) =>
        {
            if (node.Agent.Evaluations.Count > 1) return Decide(request);
            await write(says);
            return new AgentRunResult(1, false);
        };
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.LastAttempt is not null);
        var job = node.Ledger.GetJob(id)!;
        Assert.Equal((JobStatus.Queued, 0, cause), (job.Status, job.AttemptCount, job.LastAttempt!.Cause));
        Assert.Single(node.Agent.Evaluations);
        Assert.False(node.Agents.StatusOf("claude")!.Installed);
        if (cause == "usage-limit")
            await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, TimeSpan.FromMinutes(5));
    }

    // AC5
    [Fact]
    public async Task Cancelling_during_an_evaluation_stops_it_and_it_is_not_repeated()
    {
        await using var node = await StartAsync();
        node.Agent.EvaluateStreaming = async (_, _, ct) => { await Task.Delay(Timeout.Infinite, ct); return new AgentRunResult(0, false); };
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Agent.Evaluations.Count == 1);
        await node.PostAsync($"/api/jobs/{id}/cancel");
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Cancelled);
        Assert.Single(node.Agent.Evaluations);
    }
}
