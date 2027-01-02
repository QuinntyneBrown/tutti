// Traces to: L2-358
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>The next attempt gets the end of a failure, where its remedy stands (L2-358).</summary>
public sealed class FailureEndingTests
{
    private const string Cause = "The approved frames are missing.";
    private const string Remedy = "Add the folder Events Reference Inputs in Settings under Job access.";

    /// <summary>Fails once with a report of the given length, then succeeds. Gives the second attempt's instructions.</summary>
    private static async Task<(string Instructions, JobState Failed)> AfterAsync(int filler)
    {
        await using var node = await StartAsync();
        var report = $"TUTTI_FAILED\n{Cause} {string.Concat(Enumerable.Repeat("detail ", filler / 7))}{Remedy}";
        node.Agent.Script = (request, token) =>
            (node.Agent.Runs.Count > 1 ? Answers("TUTTI_OK\ndone") : Answers(report))(request, token);
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { title = "Export", prompt = "Export the shop." });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var id = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.LastAttempt is not null);
        var failed = node.Ledger.GetJob(id)!;
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, TimeSpan.FromMinutes(1));
        return (string.Join("\n", node.Agent.Runs.ElementAt(1).Arguments), failed);
    }

    // AC1
    [Fact]
    public async Task A_failure_that_was_recorded_whole_reaches_the_next_attempt_whole()
    {
        var (instructions, failed) = await AfterAsync(2_000);
        Assert.Equal("reported-blocker", failed.LastAttempt!.Cause);
        Assert.Contains(JsonEncodedText.Encode(failed.LastAttempt.Summary!).ToString(), instructions);
        Assert.Contains(Remedy, instructions);
    }

    // AC2
    [Fact]
    public async Task A_failure_too_long_to_record_keeps_its_start_and_its_end()
    {
        var (instructions, failed) = await AfterAsync(20_000);
        Assert.InRange(failed.LastAttempt!.Summary!.Length, 3_900, 4_000);
        Assert.StartsWith(Cause, failed.LastAttempt.Summary);
        Assert.EndsWith(Remedy, failed.LastAttempt.Summary);
        Assert.Contains(Cause, instructions);
        Assert.Contains(Remedy, instructions);
    }
}
