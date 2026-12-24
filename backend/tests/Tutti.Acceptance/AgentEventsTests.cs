// Traces to: L2-272
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>What an agent's own events say about its run: session, activity, turns and usage (L2-272).</summary>
public sealed class AgentEventsTests
{
    // Shapes from @anthropic-ai/claude-agent-sdk 0.3.358 (Claude Code 2.1.358).
    private const string Session = "5b8e7c1a-0d3f-4c2e-9a51-3f7d2c6b9e10";
    private static readonly string[] Claude =
    [
        $$"""{"type":"system","subtype":"init","session_id":"{{Session}}","cwd":"/w","tools":["Bash"],"model":"sonnet"}""",
        $$$"""{"type":"assistant","message":{"id":"m1","role":"assistant","content":[{"type":"text","text":"Running the tests.\nOne moment."}],"usage":{"input_tokens":10,"cache_read_input_tokens":90,"cache_creation_input_tokens":0,"output_tokens":5}},"parent_tool_use_id":null,"session_id":"{{{Session}}}"}""",
        $$$"""{"type":"assistant","message":{"id":"m1","role":"assistant","content":[{"type":"tool_use","id":"t1","name":"Bash","input":{"command":"npm test\n--silent"}}],"usage":{"input_tokens":10,"cache_read_input_tokens":90,"cache_creation_input_tokens":0,"output_tokens":20}},"parent_tool_use_id":null,"session_id":"{{{Session}}}"}""",
        $$$"""{"type":"user","message":{"role":"user","content":[{"type":"tool_result","tool_use_id":"t1","content":"371 passed"}]},"parent_tool_use_id":null,"session_id":"{{{Session}}}"}""",
        """{"type":"rate_limit_event","rate_limit_info":{"status":"allowed"}}""",
        $$$"""{"type":"result","subtype":"success","is_error":false,"num_turns":2,"result":"All tests pass.","total_cost_usd":3.18,"usage":{"input_tokens":1,"output_tokens":1},"modelUsage":{"sonnet":{"inputTokens":1000,"outputTokens":2000,"cacheReadInputTokens":400000,"cacheCreationInputTokens":9000,"costUSD":3.18}},"session_id":"{{{Session}}}"}""",
    ];

    // Shapes from @openai/codex-sdk 0.180.0.
    private static readonly string[] Codex =
    [
        """{"type":"thread.started","thread_id":"0199a213-81c0-7800-8aa1-bbab2a035a53"}""",
        """{"type":"turn.started"}""",
        """{"type":"item.started","item":{"id":"i1","type":"command_execution","command":"npm test","aggregated_output":"","status":"in_progress"}}""",
        """{"type":"item.completed","item":{"id":"i1","type":"command_execution","command":"npm test","aggregated_output":"1 failed\n","exit_code":1,"status":"failed"}}""",
        """{"type":"item.completed","item":{"id":"i2","type":"file_change","changes":[{"path":"src/a.ts","kind":"update"}],"status":"completed"}}""",
        """{"type":"item.completed","item":{"id":"i3","type":"agent_message","text":"Fixed the failing test."}}""",
        """{"type":"turn.completed","usage":{"input_tokens":24763,"cached_input_tokens":24448,"cache_write_input_tokens":0,"output_tokens":122,"reasoning_output_tokens":0}}""",
    ];

    private static Func<AgentRunRequest, CancellationToken, Task<(IReadOnlyList<string>, AgentRunResult)>> Prints(IReadOnlyList<string> lines, string? answer = null, int exit = 0) =>
        (request, _) =>
        {
            if (answer is not null) File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, answer);
            return Task.FromResult((lines, new AgentRunResult(exit, false)));
        };

    private static async Task<JobState> JobAsync(WorkingNode node, object? extra = null)
    {
        var body = new JsonObject { ["title"] = "Fix the export", ["prompt"] = "Fix it.", ["kind"] = "review" };
        if (extra is not null) foreach (var (key, value) in System.Text.Json.JsonSerializer.SerializeToNode(extra)!.AsObject()) body[key] = value?.DeepClone();
        var response = await node.Client.PostAsync("/api/jobs", new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var id = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status is JobStatus.Succeeded or JobStatus.Failed, TimeSpan.FromMinutes(1));
        return node.Ledger.GetJob(id)!;
    }

    private static string Log(WorkingNode node, JobState job) => node.Node.Services.GetRequiredService<OutputLog>().ReadText(job.JobId);

    // AC1, AC4, AC5
    [Fact]
    public async Task Claudes_events_give_its_session_turns_and_usage_and_readable_output()
    {
        await using var node = await StartAsync(agents: ["claude"]);
        node.Agent.Script = Prints(Claude);

        var job = await JobAsync(node);

        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Equal("All tests pass.", job.Result!.Summary);
        Assert.Equal("All tests pass.", job.Result.Output!.Value.GetString());
        var run = job.Run!;
        Assert.Equal(("claude", true, Session), (run.Agent, run.Structured, run.Session));
        Assert.Equal((2, 410_000L, 2000L, 3.18m), (run.Turns, run.InputTokens, run.OutputTokens, run.CostUsd));
        Assert.NotNull(run.ActiveAt);
        Assert.Null(run.Doing);
        Assert.Equal("Running the tests.\nOne moment.\n$ npm test\nAll tests pass.\n", Log(node, job));
        Assert.Equal(["--output-format", "stream-json", "--verbose"], node.Agent.Runs.Single().Arguments.TakeLast(3));
        var shown = await node.GetAsync($"/api/jobs/{job.JobId}");
        Assert.Equal(Session, shown["run"]!["session"]!.GetValue<string>());
    }

    // AC2, AC4
    [Fact]
    public async Task Codexs_events_give_the_same()
    {
        await using var node = await StartAsync(agents: ["codex"]);
        node.Agent.Script = Prints(Codex);

        var job = await JobAsync(node);

        Assert.Equal("Fixed the failing test.", job.Result!.Summary);
        var run = job.Run!;
        Assert.Equal(("codex", "0199a213-81c0-7800-8aa1-bbab2a035a53", 1, 24_763L, 122L), (run.Agent, run.Session, run.Turns, run.InputTokens, run.OutputTokens));
        Assert.Null(run.CostUsd); // Codex doesn't report one, and unavailable is never zero
        Assert.Equal("$ npm test\n1 failed\nExit code 1\n› Edited src/a.ts\nFixed the failing test.\n", Log(node, job));
        Assert.Contains("--json", node.Agent.Runs.Single().Arguments);
    }

    // AC1: while it runs
    [Fact]
    public async Task A_running_job_shows_what_its_agent_is_doing()
    {
        await using var node = await StartAsync(agents: ["claude"]);
        var go = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.Agent.Streaming = async (_, write, ct) =>
        {
            foreach (var line in Claude.Take(3)) await write(line);
            await go.Task.WaitAsync(ct);
            foreach (var line in Claude.Skip(3)) await write(line);
            return new AgentRunResult(0, false);
        };
        var response = JobAsync(node);
        AgentRun? Run() => node.Ledger.GetJob(node.Node.Services.GetRequiredService<JobWorker>().RunningJobIds.FirstOrDefault())?.Run;
        await node.EventuallyAsync(() => Run()?.Doing is not null);
        Assert.Equal(("npm test", 100L, 20L, 1), (Run()!.Doing, Run()!.InputTokens, Run()!.OutputTokens, Run()!.Turns));
        go.SetResult();
        await response;
    }

    // AC3
    [Theory]
    [InlineData("agy")]
    [InlineData("copilot")]
    public async Task Other_agents_keep_plain_text_and_report_nothing_else(string agent)
    {
        await using var node = await StartAsync(agents: [agent]);
        node.Agent.Script = Prints(["{\"type\":\"result\",\"result\":\"not an event\"}", "Finished."]);

        var job = await JobAsync(node);

        Assert.Equal("{\"type\":\"result\",\"result\":\"not an event\"}\nFinished.\n", Log(node, job));
        Assert.Equal((agent, false, null, null, null, null), (job.Run!.Agent, job.Run.Structured, job.Run.Session, job.Run.Turns, job.Run.InputTokens, job.Run.CostUsd));
    }

    // AC3
    [Fact]
    public async Task A_custom_template_is_never_rewritten_and_its_output_never_parsed()
    {
        await using var node = await StartAsync(agents: ["claude"], setup: n =>
        {
            n.WithSetting("Tutti:Agents:claude:Arguments:0", "-p");
            n.WithSetting("Tutti:Agents:claude:Arguments:1", "{prompt}");
        });
        node.Agent.Script = Prints(Claude);

        var job = await JobAsync(node);

        Assert.Equal(2, node.Agent.Runs.Single().Arguments.Count);
        Assert.Equal(Claude.Length, Log(node, job).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.False(job.Run!.Structured);
    }

    // AC4: a secret that JSON escapes is still found
    [Fact]
    public async Task Secrets_are_redacted_after_decoding()
    {
        await using var node = await StartAsync(agents: ["claude"]);
        node.Node.Services.GetRequiredService<Tutti.Testing.FakeEnvironment>().Variables["SERVICE_TOKEN"] = "pass\"word\\12345";
        node.Agent.Script = Prints(
        [
            """{"type":"assistant","message":{"id":"m1","content":[{"type":"text","text":"It is pass\"word\\12345 here"},{"type":"tool_use","id":"t1","name":"Bash","input":{"command":"login pass\"word\\12345"}}]}}""",
            """{"type":"result","subtype":"success","num_turns":1,"result":"Used pass\"word\\12345."}""",
        ]);

        var job = await JobAsync(node);

        Assert.Equal("It is [REDACTED] here\n$ login [REDACTED]\nUsed [REDACTED].\n", Log(node, job));
        Assert.Equal("Used [REDACTED].", job.Result!.Summary);
        Assert.DoesNotContain("12345", string.Join("", node.Ledger.EventsFor(job.JobId).Select(e => e.ToString())));
    }

    // AC6
    [Fact]
    public async Task Unknown_and_malformed_events_stay_text_and_the_run_goes_on()
    {
        await using var node = await StartAsync(agents: ["claude"]);
        string[] odd = ["{\"type\":\"brand_new\",\"x\":1}", "{\"type\":\"assistant\",\"message\":7}", "{\"type\":\"assi", "npm warn deprecated", "[1,2]"];
        node.Agent.Script = Prints([Claude[0], .. odd, Claude[^1]]);

        var job = await JobAsync(node);

        Assert.Equal(string.Join("\n", odd) + "\nAll tests pass.\n", Log(node, job));
        Assert.Equal("All tests pass.", job.Result!.Summary);
    }

    // AC5: exit rules, output file and schema work as before
    [Fact]
    public async Task The_answer_file_and_its_schema_come_before_the_last_message()
    {
        await using var node = await StartAsync(agents: ["claude"]);
        node.Agent.Script = Prints(Claude, """{ "total": 3 }""");
        var output = new { output = new { format = "json", schema = new { type = "object", required = new[] { "total" } } } };
        Assert.Equal(3, (await JobAsync(node, output)).Result!.Output!.Value.GetProperty("total").GetInt32());

        node.Agent.Script = Prints(Claude, "{}");
        var refused = await JobAsync(node, output);
        Assert.Equal((JobStatus.Failed, "output-rejected"), (refused.Status, refused.Cause));

        node.Agent.Script = Prints([.. Claude.Take(3), """{"type":"result","subtype":"error_during_execution","is_error":true,"num_turns":1,"errors":["API Error: 500"]}"""], exit: 1);
        var failed = await JobAsync(node, new { maxAttempts = 1 });
        Assert.Equal((JobStatus.Failed, 1), (failed.Status, failed.Result!.ExitCode));
        Assert.EndsWith("API Error: 500", failed.Result.Summary);
    }

    // AC1 with L2-271: the structured reset time counts when the message has none
    [Fact]
    public async Task A_rejected_rate_limit_event_gives_the_reset_time()
    {
        await using var node = await StartAsync(agents: ["claude"]);
        var resets = node.Time.GetUtcNow().AddHours(3).ToUnixTimeSeconds();
        var limited = true;
        node.Agent.Script = (request, ct) => limited
            ? Prints([Claude[0], $$$"""{"type":"rate_limit_event","rate_limit_info":{"status":"rejected","resetsAt":{{{resets}}}}}""",
                """{"type":"result","subtype":"success","is_error":true,"num_turns":1,"result":"You've hit your session limit"}"""], exit: 1)(request, ct)
            : Prints(Claude)(request, ct);
        var job = JobAsync(node);
        for (var i = 0; i < 200 && node.Agents.StatusOf("claude")!.Reason is null; i++) await Task.Delay(15);
        var status = node.Agents.StatusOf("claude")!;
        limited = false;
        Assert.Equal(("usage-limit", DateTimeOffset.FromUnixTimeSeconds(resets).AddMinutes(1)), (status.Reason, status.ResumesAt));
        Assert.Equal((JobStatus.Succeeded, 0), ((await job).Status, (await job).AttemptCount));
    }
}
