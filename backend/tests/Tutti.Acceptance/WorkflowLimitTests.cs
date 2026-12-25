// Traces to: L2-282
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>The most a run may use (L2-282).</summary>
public sealed class WorkflowLimitTests
{
    /// <summary>Agents that work until the test lets a step end. Each reports what it cost, or nothing.</summary>
    private sealed class Steps
    {
        private readonly ConcurrentDictionary<string, TaskCompletionSource> _ends = new();
        public ConcurrentQueue<string> Started { get; } = new();
        public decimal? Cost { get; init; }
        private TaskCompletionSource Of(string step) => _ends.GetOrAdd(step, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));
        public void End(int step) => Of($"Step {step}.").TrySetResult();

        public async Task<(IReadOnlyList<string>, AgentRunResult)> Run(AgentRunRequest request, CancellationToken ct)
        {
            var step = request.Arguments[1].Split('\n')[^1];
            Started.Enqueue(step);
            await Of(step).Task.WaitAsync(ct);
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\ndone");
            string[] lines = Cost is null ? ["done"] : [$$$"""{"type":"result","subtype":"success","num_turns":1,"result":"done","total_cost_usd":{{{Cost}}},"modelUsage":{"m":{"inputTokens":1,"outputTokens":1} } }"""];
            return (lines, new AgentRunResult(0, false));
        }
    }

    private static JsonObject With(JsonObject limits, params JsonObject[] cards)
    {
        var definition = Definition(cards);
        definition["unattended"] = new JsonObject { ["limits"] = limits };
        return definition;
    }

    private static Task<JsonObject> UsedAsync(WorkingNode node, Guid run) => node.GetAsync($"/api/workflows/{run}/limits");
    private static string[] Names(JsonObject used, string list) => [.. used[list]!.AsArray().Select(n => n!.GetValue<string>())];

    // AC1, AC2, AC3
    [Fact]
    public async Task At_a_limit_running_jobs_finish_and_the_rest_waits_until_it_is_raised()
    {
        await using var node = await StartAsync();
        var steps = new Steps();
        node.Agent.Script = steps.Run;
        var run = await node.RunDefinitionAsync(With(new() { ["attempts"] = 2 }, Card(1), Card(2, 1), Card(3, 2), Card(4, 3)));
        steps.End(1);
        await node.EventuallyAsync(() => steps.Started.Contains("Step 2."));
        await node.EventuallyAsync(async () => Names(await UsedAsync(node, run), "reached") is ["attempts"] && (await UsedAsync(node, run))["held"]!.GetValue<int>() == 2);
        steps.End(2);
        await node.EventuallyAsync(async () => (await node.JobAsync(run, 2)).Status == JobStatus.Succeeded);
        for (var i = 0; i < 40; i++) { node.Time.Advance(TimeSpan.FromMinutes(1)); await Task.Delay(5); }
        Assert.Equal(["Step 1.", "Step 2."], steps.Started);
        var held = await node.JobAsync(run, 3);
        Assert.Equal((JobStatus.Queued, true), (held.Status, held.OnHold));
        Assert.Equal("run-limit", (await node.GetAsync($"/api/jobs/{held.JobId}"))["waiting"]!["reason"]!.GetValue<string>());

        steps.End(3);
        steps.End(4);
        Assert.Equal(HttpStatusCode.BadRequest, (await node.Client.PostAsJsonAsync($"/api/workflows/{run}/limits", new { attempts = 0 })).StatusCode);
        await node.PostAsync($"/api/workflows/{run}/limits", new { attempts = 10 });
        await node.UntilAsync(run, "Succeeded");
        var used = await UsedAsync(node, run);
        Assert.Equal((4, 10, 0), (used["attempts"]!.GetValue<int>(), used["limits"]!["attempts"]!.GetValue<int>(), used["held"]!.GetValue<int>()));
        Assert.Equal(1, (await node.GetAsync($"/api/workflows/{run}/score"))["interventions"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.Conflict, (await node.Client.PostAsJsonAsync($"/api/workflows/{run}/limits", new { })).StatusCode);
    }

    // AC2: the owner stops instead
    [Fact]
    public async Task A_run_at_its_limit_can_be_stopped_with_its_nested_runs_and_pauses()
    {
        await using var node = await StartAsync();
        var steps = new Steps();
        node.Agent.Script = steps.Run;
        await node.SetAsync(new { slots = 3 });
        var nested = new JsonObject
        {
            ["id"] = 2, ["title"] = "Inner", ["kind"] = "workflow", ["prompt"] = "", ["x"] = 40, ["y"] = 44, ["after"] = new JsonArray(),
            ["workflow"] = Definition(Card(5), Card(6, 5)),
        };
        var pause = new JsonObject { ["id"] = 3, ["title"] = "Look", ["kind"] = "pause", ["prompt"] = "Look.", ["x"] = 60, ["y"] = 44, ["after"] = new JsonArray(2) };
        var run = await node.RunDefinitionAsync(With(new() { ["elapsedHours"] = 0.5 }, Card(1), nested, pause, Card(4, 3)));
        await node.EventuallyAsync(() => steps.Started.Count == 2);
        await node.EventuallyAsync(async () => Names(await UsedAsync(node, run), "reached") is ["elapsed"], TimeSpan.FromMinutes(2));
        await node.PostAsync($"/api/workflows/{run}/stop");
        await node.UntilAsync(run, "Cancelled");
        await node.EventuallyAsync(async () => (await node.RunDetailAsync(run))["hasPendingWork"] is null);
        Assert.Equal(2, steps.Started.Count);
        Assert.Equal(HttpStatusCode.NotFound, (await node.Client.PostAsync($"/api/workflows/{Guid.NewGuid()}/stop", null)).StatusCode);
    }

    // AC4
    [Fact]
    public async Task Usage_is_the_sum_of_what_agents_reported_and_unknown_is_not_zero()
    {
        await using var node = await StartAsync(agents: ["claude", "copilot"]);
        var priced = new Steps { Cost = 3.18m };
        node.Agent.Script = priced.Run;
        foreach (var step in new[] { 1, 2, 3 }) priced.End(step);
        var run = await node.RunDefinitionAsync(With(new() { ["usageUsd"] = 6 }, Card(1), Card(2, 1), Card(3, 2)));
        await node.EventuallyAsync(async () => Names(await UsedAsync(node, run), "reached") is ["usage"]);
        var used = await UsedAsync(node, run);
        Assert.True(used["usageUsd"]!.GetValue<decimal>() >= 6.36m);
        Assert.Empty(Names(used, "unreported"));

        // An agent that says nothing about cost never reaches the limit, and is named.
        node.Agent.Script = Answers("TUTTI_OK\ndone");
        var silent = await node.RunDefinitionAsync(With(new() { ["usageUsd"] = 1 }, Card(1), Card(2, 1)));
        await node.UntilAsync(silent, "Succeeded");
        used = await UsedAsync(node, silent);
        Assert.Null(used["usageUsd"]);
        Assert.NotEmpty(Names(used, "unreported"));
        Assert.Empty(Names(used, "reached"));
    }

    // AC2, AC3, AC5
    [Fact]
    public async Task Each_limit_is_announced_once_near_and_once_reached_and_survives_a_restart()
    {
        var data = Directory.CreateTempSubdirectory("tutti-limits-").FullName;
        Guid run;
        async Task ConfigureAsync(WorkingNode node) => (await node.Client.PutAsJsonAsync("/api/workflows/email", new
        {
            email = "owner@example.org", host = "smtp.example.org", port = 587, username = "owner", password = "app-password",
        })).EnsureSuccessStatusCode();
        string[] Bodies(WorkingNode node) => [.. node.Node.Services.GetRequiredService<FakeWorkflowMailer>().Attempts.Select(a => a.Body)];
        await using (var node = await StartAsync(data, accepting: false))
        {
            await ConfigureAsync(node);
            var definition = With(new() { ["elapsedHours"] = 2.5 }, Card(1), Card(2, 1));
            definition["unattended"]!["email"] = new JsonObject { ["failed"] = true };
            run = await node.RunDefinitionAsync(definition);
            await node.EventuallyAsync(async () => Names(await UsedAsync(node, run), "near") is ["elapsed"], TimeSpan.FromMinutes(5));
            await node.EventuallyAsync(() => Bodies(node).Length == 1, TimeSpan.FromSeconds(20));
            Assert.Contains("Elapsed time\n80% of its limit is used. The limit is 2.5 h.", Bodies(node)[0]);
            await node.EventuallyAsync(() => Bodies(node).Length == 2, TimeSpan.FromSeconds(30));
            Assert.Contains("Its limit of 2.5 h is reached. The remaining steps are held.", Bodies(node)[1]);
            Assert.True((await node.JobAsync(run, 1)).OnHold);
        }
        await using var next = await StartAsync(data, accepting: true, setup: null);
        await ConfigureAsync(next);
        next.Time.Advance(TimeSpan.FromHours(3));
        for (var i = 0; i < 60; i++) { next.Time.Advance(TimeSpan.FromSeconds(30)); await Task.Delay(5); }
        Assert.Empty(Bodies(next));
        Assert.Equal((JobStatus.Queued, true), ((await next.JobAsync(run, 1)).Status, (await next.JobAsync(run, 1)).OnHold));
        await next.PostAsync($"/api/workflows/{run}/limits", new { elapsedHours = 1000 });
        await next.UntilAsync(run, "Succeeded");
    }

    // AC1, AC5
    [Fact]
    public async Task Limits_travel_with_files_and_a_nested_workflow_uses_the_outer_ones()
    {
        await using var node = await StartAsync();
        var file = await node.Client.PostAsJsonAsync("/api/workflows/download", With(new() { ["agentHours"] = 1.5, ["usageUsd"] = 20 }, Card(1)));
        var draft = await node.Client.PostAsync("/api/workflows/upload",
            new StringContent(await file.Content.ReadAsStringAsync(), System.Text.Encoding.UTF8, "application/json"));
        var limits = (await draft.Content.ReadFromJsonAsync<JsonObject>())!["unattended"]!["limits"]!;
        Assert.Equal("{\"agentHours\":1.5,\"usageUsd\":20}", limits.ToJsonString());

        var inner = new JsonObject
        {
            ["id"] = 1, ["title"] = "Inner", ["kind"] = "workflow", ["prompt"] = "", ["x"] = 40, ["y"] = 44, ["after"] = new JsonArray(),
            ["workflow"] = With(new() { ["attempts"] = 1 }, Card(5), Card(6, 5), Card(7, 6)),
        };
        var run = await node.RunDefinitionAsync(With(new() { ["attempts"] = 30 }, inner));
        await node.UntilAsync(run, "Succeeded");
        Assert.Equal(3, (await UsedAsync(node, run))["attempts"]!.GetValue<int>());
    }
}
