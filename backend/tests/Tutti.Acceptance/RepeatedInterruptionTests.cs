// Traces to: L2-361
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>A job that the node keeps crashing under makes room for the others (L2-361).</summary>
public sealed class RepeatedInterruptionTests
{
    /// <summary>Starts the node with an agent that never ends. Jobs are accepted only then, so no run ends by itself.</summary>
    private static async Task<WorkingNode> HangingAsync(string data)
    {
        var node = await StartAsync(data, accepting: false);
        node.Agent.Script = async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ([], new AgentRunResult(0, false));
        };
        await node.SetAsync(new { accepting = true });
        return node;
    }

    private static async Task CrashAsync(WorkingNode node, Guid job)
    {
        await node.EventuallyAsync(() => node.Ledger.GetJob(job) is { Status: JobStatus.Running, StartedAt: not null });
        await node.SetAsync(new { accepting = false });
        await node.Node.KillAsync();
    }

    // AC1, AC2
    [Fact]
    public async Task The_first_crash_costs_no_wait_and_the_second_in_a_row_does()
    {
        var data = TestNode.NewDataDirectory();
        var node = await HangingAsync(data);
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { title = "Heavy", prompt = "Use all the memory." });
        var id = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
        await CrashAsync(node, id);

        node = await StartAsync(data, accepting: false);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Queued);
        Assert.Null(node.Ledger.GetJob(id)!.NotBefore);
        await node.DisposeAsync();

        await CrashAsync(await HangingAsync(data), id);

        await using var last = await StartAsync(data, accepting: false);
        await last.EventuallyAsync(() => last.Ledger.GetJob(id)!.Status == JobStatus.Queued);
        var job = last.Ledger.GetJob(id)!;
        Assert.InRange((job.NotBefore!.Value - HybridTimestamp.ToDateTime(job.UpdatedTimestamp)).TotalSeconds, 29.5, 36.5);
        Assert.Equal(2, job.AttemptCount);
        // It is still tried, and ends.
        await last.SetAsync(new { accepting = true });
        await last.EventuallyAsync(() => last.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, TimeSpan.FromSeconds(5));
    }

    private static LedgerEvent[] Job(params string[] causes) =>
        [new JobCreated { Draft = new JobDraft { Title = "x", Prompt = "x" } }, .. causes.Select(cause => cause == "node-stopping"
            ? new JobRequeued { Reason = cause, ConsumesAttempt = false }
            : new JobRequeued { Reason = cause, Attempt = new FailedAttempt(cause, cause) })];

    // AC1, AC2: the waits of L2-270, and a run that ended in another way starts the count over
    [Theory]
    [InlineData(null)]
    [InlineData(30, "interrupted")]
    [InlineData(120, "interrupted", "node-stopping", "interrupted")]
    [InlineData(600, "interrupted", "interrupted", "interrupted", "interrupted", "interrupted")]
    [InlineData(null, "interrupted", "interrupted", "agent-error")]
    public void Each_interruption_in_a_row_waits_longer(int? seconds, params string[] before)
    {
        var now = DateTimeOffset.UnixEpoch;
        Assert.Equal(seconds is { } s ? now.AddSeconds(s) : null, AttemptPolicy.AfterInterruption(Job(before), now, 0));
    }

    // AC3
    [Theory]
    [InlineData(false, "interrupted", "interrupted", "interrupted")]
    [InlineData(false, "agent-error", "interrupted", "agent-error")]
    [InlineData(true, "agent-error", "interrupted", "agent-error", "agent-error")]
    [InlineData(true, "interrupted", "interrupted", "interrupted", "interrupted")]
    public void A_single_interruption_is_not_a_failure_of_the_job(bool spent, params string[] causes) =>
        Assert.Equal(spent, Evaluation.Spent(Job(causes)));
}
