// Traces to: L2-359
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>A run goes on without a step that may be missing, while that step's job is still tried (L2-359).</summary>
public sealed class SpentStepTests
{
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(20);

    private static JsonObject Optional(JsonObject card)
    {
        card["onFailure"] = "continue";
        return card;
    }

    private static string Status(JsonObject run, int card) =>
        run["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == card)!["status"]!.GetValue<string>();

    // AC1, AC3
    [Fact]
    public async Task Later_steps_run_after_three_failures_and_the_step_is_still_tried()
    {
        await using var node = await StartAsync();
        var repaired = false;
        node.Agent.Script = (request, ct) => (request.Arguments[1].EndsWith("Step 1.", StringComparison.Ordinal) && !repaired
            ? Answers(null, 1, "connection reset") : Answers("TUTTI_OK\ndone"))(request, ct);
        var run = await node.RunAsync(Optional(Card(1)), Card(2, 1));

        await node.UntilAsync(run, "Completed with gaps", Step);
        var step = await node.JobAsync(run, 1);
        Assert.False(step.Status.IsTerminal());
        Assert.InRange(step.AttemptCount, 3, int.MaxValue);
        var next = (await node.JobAsync(run, 2)).Draft.Prompt;
        Assert.Contains("- Step 1, \"Job 1\": agent-error: ", next);
        Assert.Contains("connection reset", next);

        // Its late result is kept, but the run doesn't claim that the later steps had it.
        repaired = true;
        await node.EventuallyAsync(() => node.Ledger.GetJob(step.JobId)!.Status == JobStatus.Succeeded, TimeSpan.FromMinutes(1));
        var detail = await node.RunDetailAsync(run);
        Assert.Equal(("Completed with gaps", "Skipped"), (detail["status"]!.GetValue<string>(), Status(detail, 1)));
    }

    // AC2
    [Fact]
    public async Task A_step_that_its_evaluator_sends_back_for_repair_is_waited_for()
    {
        await using var node = await StartAsync();
        var rounds = 0;
        node.Agent.Evaluate = request => request.Arguments[1].Contains("Step 1.", StringComparison.Ordinal) && !request.Arguments[1].Contains("Step 2.", StringComparison.Ordinal) && ++rounds < 6
            ? """[{"criterion":0,"outcome":"fix","evidence":"One more file."}]""" : """[{"criterion":0,"outcome":"pass","evidence":"Checked."}]""";
        var run = await node.RunAsync(Optional(Card(1)), Card(2, 1));
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromMinutes(1));
        Assert.Equal(5, (await node.JobAsync(run, 1)).AttemptCount);
        Assert.DoesNotContain("Input is missing", (await node.JobAsync(run, 2)).Draft.Prompt);
    }

    // AC4
    [Fact]
    public async Task A_step_without_the_choice_is_waited_for()
    {
        await using var node = await StartAsync();
        var failures = 5;
        node.Agent.Script = (request, ct) => (request.Arguments[1].EndsWith("Step 1.", StringComparison.Ordinal) && failures-- > 0
            ? Answers(null, 1) : Answers("TUTTI_OK\ndone"))(request, ct);
        var run = await node.RunAsync(Card(1), Card(2, 1));
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromMinutes(1));
        Assert.Equal(5, (await node.JobAsync(run, 1)).AttemptCount);
    }
}
