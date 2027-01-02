// Traces to: L2-357
using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>Instructions that don't fit a command line reach every agent in a file (L2-357).</summary>
public sealed partial class LongInstructionsTests
{
    /// <summary>What Windows accepts for a whole command line.</summary>
    private const int WindowsLimit = 32_767;
    private static readonly string Long = string.Concat(Enumerable.Repeat("é \"quoted\" {prompt}\\ $\r\n", 2_000)) + "last 🏀";

    [GeneratedRegex(@"instructions are in the file (?<path>.+?\.md)\.")]
    private static partial Regex Pointer();

    /// <summary>The instructions as the agent gets them, and the file they were in. Checks that the program could start.</summary>
    private static (string Text, string? File) Instructions(AgentRunRequest request)
    {
        Assert.True(request.Arguments.Sum(a => a.Length + a.Count(c => c is '"' or '\\') + 3) < WindowsLimit, "Windows can't start this command.");
        var all = string.Join("\n", request.Arguments);
        return Pointer().Match(all) is { Success: true } m ? (File.ReadAllText(m.Groups["path"].Value), m.Groups["path"].Value) : (all, null);
    }

    private static async Task<JobState> RunAsync(WorkingNode node, string prompt)
    {
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { title = "Export", prompt });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var id = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded || node.Ledger.GetJob(id)!.LastAttempt is not null);
        return node.Ledger.GetJob(id)!;
    }

    // AC1, AC3
    [Theory]
    [InlineData("claude", false)]
    [InlineData("agy", false)]
    [InlineData("copilot", false)]
    [InlineData("claude", true)]
    public async Task A_long_prompt_reaches_the_agent_whole_and_its_file_is_deleted(string agent, bool custom)
    {
        await using var node = await StartAsync(agents: [agent], setup: custom ? n => n.WithSetting($"Tutti:Agents:{agent}:Arguments:0", "--ask={prompt}") : null);
        var seen = new ConcurrentQueue<(string Text, string? File)>();
        node.Agent.Script = (request, ct) => { seen.Enqueue(Instructions(request)); return Answers("TUTTI_OK\ndone")(request, ct); };
        node.Agent.Evaluate = request => { seen.Enqueue(Instructions(request)); return """[{"criterion":0,"outcome":"pass","evidence":"Checked."}]"""; };

        var job = await RunAsync(node, Long);

        Assert.Equal((JobStatus.Succeeded, null), (job.Status, job.LastAttempt?.Summary));
        var run = seen.First();
        Assert.EndsWith(Long, run.Text);
        Assert.StartsWith("You are running as Tutti job", run.Text);
        Assert.All(seen, s => Assert.NotNull(s.File));
        await node.EventuallyAsync(() => seen.All(s => !File.Exists(s.File)));
    }

    // AC2
    [Fact]
    public async Task A_large_result_reaches_the_evaluator_whole()
    {
        await using var node = await StartAsync();
        var result = "start " + new string('x', 200_000) + " end";
        node.Agent.Script = Answers(result);
        var evidence = "";
        node.Agent.Evaluate = request => { evidence = Instructions(request).Text; return """[{"criterion":0,"outcome":"pass","evidence":"Checked."}]"""; };
        var job = await RunAsync(node, "Export it.");
        Assert.Equal((JobStatus.Succeeded, null), (job.Status, job.LastAttempt?.Summary));
        Assert.Contains(result, evidence);
    }

    // AC4
    [Fact]
    public async Task Short_instructions_stay_an_argument()
    {
        await using var node = await StartAsync();
        await RunAsync(node, "Export it.");
        Assert.EndsWith("Export it.", Assert.Single(node.Agent.Runs).Arguments[1]);
        Assert.Null(Instructions(Assert.Single(node.Agent.Evaluations)).File);
    }
}
