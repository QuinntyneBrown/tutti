// Traces to: L2-356
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>The same gap, evaluation after evaluation, is recognised so that the job can end (L2-356).</summary>
public sealed class RepeatedGapTests
{
    private const string Stuck = "stayed open";
    private static readonly TimeSpan Step = TimeSpan.FromMinutes(1);

    private static string Finding(int criterion, string outcome) =>
        $$"""{"criterion":{{criterion}},"outcome":"{{outcome}}","evidence":"The maintainer of Shop must approve the fix."}""";

    private static string Said(AgentRunRequest request) => string.Join("\n", request.Arguments);

    private static async Task<Guid> SubmitAsync(WorkingNode node, params string[] evaluation)
    {
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { title = "Export", prompt = "Export the shop.", evaluation });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
    }

    // AC1, AC2, AC4
    [Fact]
    public async Task After_three_evaluations_with_the_same_gap_the_evaluator_and_the_agent_are_told()
    {
        await using var node = await StartAsync();
        // As the live evaluators did: it asks for the same repair until it knows that it repeats itself.
        node.Agent.Evaluate = request => $"[{Finding(0, Said(request).Contains(Stuck) ? "descope" : "fix")}]";
        var id = await SubmitAsync(node);

        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);

        var reviews = node.Agent.Evaluations.Select(Said).ToArray();
        Assert.Equal(4, reviews.Length);
        Assert.All(reviews[..3], review => Assert.DoesNotContain(Stuck, review));
        Assert.Contains("Criterion 0 stayed open in 3 evaluations in a row", reviews[3]);
        var runs = node.Agent.Runs.Select(Said).ToArray();
        Assert.All(runs[..3], run => Assert.DoesNotContain(Stuck, run));
        Assert.Contains("Criterion 0 stayed open in 3 evaluations in a row", runs[3]);
        // The reason is kept, and the job doesn't claim the scope was delivered.
        var job = await node.GetAsync($"/api/jobs/{id}");
        Assert.Equal("Verified with descopes", job["evaluation"]!["phase"]!.GetValue<string>());
        Assert.Contains("maintainer of Shop", job["evaluation"]!["findings"]!.ToJsonString());
    }

    // AC3
    [Fact]
    public async Task Knowing_that_a_gap_repeats_never_ends_the_job_by_itself()
    {
        await using var node = await StartAsync();
        node.Agent.Evaluate = _ => $"[{Finding(0, node.Agent.Evaluations.Count < 7 ? "fix" : "pass")}]";
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);
        Assert.Equal(6, node.Ledger.GetJob(id)!.AttemptCount);
        Assert.Contains("stayed open in 6 evaluations", Said(node.Agent.Evaluations.Last()));
        Assert.Equal("Verified", (await node.GetAsync($"/api/jobs/{id}"))["evaluation"]!["phase"]!.GetValue<string>());
    }

    // AC1: counted per criterion, and a pass starts it over
    [Fact]
    public void Each_criterion_is_counted_by_itself_and_other_interruptions_do_not_count()
    {
        static JobRequeued Evaluated(params string[] outcomes) =>
            new() { Reason = "evaluation", Findings = [.. outcomes.Select((o, i) => new Finding(i, o, "x"))] };
        LedgerEvent[] events =
        [
            Evaluated("fix", "fix"), Evaluated("fix", "pass"), new JobRequeued { Reason = "node-stopping", ConsumesAttempt = false },
            Evaluated("fix", "fix"), new JobRequeued { Reason = "agent-error" },
        ];
        Assert.Equal([new(0, 3), new(1, 1)], Evaluation.OpenRounds(events).OrderBy(r => r.Key));
        Assert.Empty(Evaluation.OpenRounds([Evaluated("fix"), Evaluated("descope")]));
    }
}
