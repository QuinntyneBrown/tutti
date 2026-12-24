// Traces to: L2-273
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>An agent that stops showing activity is stopped and its job tried again (L2-273).</summary>
public sealed class StalledAgentTests
{
    private const string Said = """{"type":"assistant","message":{"id":"m1","content":[{"type":"text","text":"Looking."}]}}""";
    private const string Tool = """{"type":"assistant","message":{"id":"m2","content":[{"type":"tool_use","id":"t1","name":"Bash","input":{"command":"npm test"}}]}}""";
    private const string StillThere = """{"type":"tool_progress","tool_use_id":"t1","tool_name":"Bash","elapsed_time_seconds":30}""";
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(10);

    /// <summary>Prints these lines and then hangs until it is stopped; the second run answers.</summary>
    private static void Hangs(WorkingNode node, params string[] lines)
    {
        var runs = 0;
        node.Agent.Streaming = async (request, write, ct) =>
        {
            if (Interlocked.Increment(ref runs) > 1)
            {
                File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\ndone");
                return new AgentRunResult(0, false);
            }
            foreach (var line in lines) await write(line);
            await Task.Delay(Timeout.Infinite, ct);
            return new AgentRunResult(0, false);
        };
    }

    private static async Task<Guid> SubmitAsync(WorkingNode node, int maxAttempts = 3)
    {
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { kind = "review", title = "Check", prompt = "Check it.", maxAttempts });
        Assert.True(response.IsSuccessStatusCode);
        var id = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.StartedAt is not null && node.Agent.Runs.Count == 1);
        return id;
    }

    /// <summary>Moves the clock on in the steps of a computer that is awake.</summary>
    private static async Task PassAsync(WorkingNode node, TimeSpan time)
    {
        for (var passed = TimeSpan.Zero; passed < time; passed += Step) { node.Time.Advance(Step); await Task.Delay(4); }
        await Task.Delay(50);
    }

    // AC1
    [Fact]
    public async Task An_agent_without_activity_is_stopped_and_its_job_tried_again()
    {
        await using var node = await StartAsync();
        Hangs(node, Said);
        var id = await SubmitAsync(node);
        await PassAsync(node, TimeSpan.FromMinutes(14));
        Assert.Equal(JobStatus.Running, node.Ledger.GetJob(id)!.Status);

        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.LastAttempt is not null, Step);
        var job = node.Ledger.GetJob(id)!;
        Assert.Equal((1, "stalled", "No activity for 15 min"), (job.AttemptCount, job.LastAttempt!.Cause, job.LastAttempt.Summary));

        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);
        Assert.Contains("It was stopped because it hung.", string.Join("\n", node.Agent.Runs.Last().Arguments));
    }

    // AC1: nothing at all is a stall too; AC2 of L2-270: the last attempt fails
    [Fact]
    public async Task An_agent_that_never_says_anything_stalls_and_the_last_attempt_fails()
    {
        await using var node = await StartAsync();
        Hangs(node);
        var id = await SubmitAsync(node, maxAttempts: 1);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Failed, Step);
        Assert.Equal("stalled", node.Ledger.GetJob(id)!.Cause);
    }

    // AC2, AC5
    [Fact]
    public async Task A_running_command_gets_the_longer_limit_even_when_it_only_says_it_is_there()
    {
        await using var node = await StartAsync();
        var write = new TaskCompletionSource<Func<string, ValueTask>>();
        node.Agent.Streaming = async (_, w, ct) =>
        {
            await w(Said);
            await w(Tool);
            write.TrySetResult(w);
            await Task.Delay(Timeout.Infinite, ct);
            return new AgentRunResult(0, false);
        };
        var id = await SubmitAsync(node);
        var say = await write.Task;
        for (var i = 0; i < 11; i++) { await PassAsync(node, TimeSpan.FromMinutes(5)); await say(StillThere); }
        Assert.Equal(JobStatus.Running, node.Ledger.GetJob(id)!.Status);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.LastAttempt is not null, Step);
        Assert.Equal("No activity for 60 min while running: npm test", node.Ledger.GetJob(id)!.LastAttempt!.Summary);
    }

    // AC3
    [Fact]
    public async Task An_agent_that_prints_only_text_is_never_stopped_for_silence()
    {
        await using var node = await StartAsync(agents: ["copilot"]);
        Hangs(node, "Working on it.");
        var id = await SubmitAsync(node);
        await PassAsync(node, TimeSpan.FromHours(2));
        var job = node.Ledger.GetJob(id)!;
        Assert.Equal((JobStatus.Running, 0, false), (job.Status, job.AttemptCount, job.Run!.Structured));
        Assert.True(node.Time.GetUtcNow() - job.Run.ActiveAt > TimeSpan.FromMinutes(100));
    }

    // AC4
    [Fact]
    public async Task The_limits_are_set_per_agent_and_can_be_off()
    {
        await using var node = await StartAsync();
        async Task<JsonNode> Claude() => (await node.GetAsync("/api/node/settings"))["agents"]!.AsArray().Single(a => a!["name"]!.GetValue<string>() == "claude")!;
        Assert.Equal((15, 60), ((await Claude())["stallMinutes"]!.GetValue<int>(), (await Claude())["toolStallMinutes"]!.GetValue<int>()));

        await node.SetAsync(new { agents = new[] { new { name = "claude", stallMinutes = 0 } } });
        Hangs(node, Said);
        var id = await SubmitAsync(node);
        await PassAsync(node, TimeSpan.FromHours(2));
        Assert.Equal(JobStatus.Running, node.Ledger.GetJob(id)!.Status);

        // It applies to the run that is going on. A page that doesn't know the limits leaves them alone.
        await node.SetAsync(new { agents = new[] { new { name = "claude", stallMinutes = 5 } } });
        await node.SetAsync(new { agents = new[] { new { name = "claude", defaultModel = "opus" } } });
        Assert.Equal(5, (await Claude())["stallMinutes"]!.GetValue<int>());
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.LastAttempt is not null, Step);
        Assert.Equal("No activity for 5 min", node.Ledger.GetJob(id)!.LastAttempt!.Summary);

        foreach (var bad in new[] { -1, 1441 })
        {
            var response = await node.Client.PutAsJsonAsync("/api/node/settings", new { agents = new[] { new { name = "claude", stallMinutes = bad } } });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("agents[0].stallMinutes", await response.Content.ReadAsStringAsync());
        }
    }

    // AC5
    [Fact]
    public async Task A_quiet_but_healthy_agent_and_a_computer_that_slept_are_left_alone()
    {
        await using var node = await StartAsync();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.Agent.Streaming = async (request, write, ct) =>
        {
            await write(Said);
            await done.Task.WaitAsync(ct);
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\ndone");
            return new AgentRunResult(0, false);
        };
        var id = await SubmitAsync(node);
        await PassAsync(node, TimeSpan.FromMinutes(10));
        node.Time.Advance(TimeSpan.FromHours(8)); // asleep
        await Task.Delay(50);
        await PassAsync(node, TimeSpan.FromMinutes(10));
        done.SetResult();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded);
        Assert.Equal(0, node.Ledger.GetJob(id)!.AttemptCount);
    }
}
