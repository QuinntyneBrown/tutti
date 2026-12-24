// Traces to: L2-277
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private static JsonObject ReleasingPlan(int rounds = 0, bool first = false, bool final = false)
    {
        var request = MergingPlan();
        request["definition"]!["cards"]![0]!["generation"] = "review";
        request["definition"]!["unattended"]!["release"] = new JsonObject { ["first"] = first, ["rounds"] = rounds, ["final"] = final };
        return request;
    }

    private static JsonElement Redo(string reason) => JsonSerializer.SerializeToElement(new
    {
        decision = "redo", commit = BaseCommit, checks = $"node --test failed {reason.Length} cases", reason
    });

    private static readonly string[] Objections =
    [
        "Handle negative numbers before adding.", "Missing documentation for exported function.", "Tests never exercise overflow boundary.",
        "Remove debugging output from console.", "Rename variables according convention.", "Wrong copyright header remains there.",
        "Performance regressed inside parser loop.",
    ];

    /// <summary>One attempt at an issue whose review objects.</summary>
    private static async Task Object(HttpClient owner, TestNode node, JsonObject run, int issue, string reason)
    {
        var service = node.Services.GetRequiredService<WorkflowService>();
        Submit(node, Latest(await ReadRun(owner, run), issue, "work"));
        service.Tick();
        Succeed(node, Latest(await ReadRun(owner, run), issue, "review"), Redo(reason));
        service.Tick();
    }

    private static string[] Releases(JsonObject run) =>
        [.. (Batch(run)["releases"]?.AsArray() ?? []).Select(r => $"{r!["what"]} {r["by"]} {r["task"]}".TrimEnd())];

    // AC1, AC2, AC4
    [Fact]
    public async Task Allowed_holds_are_released_and_recorded_until_the_run_is_verified()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var run = await Start(owner, ReleasingPlan(rounds: 1, first: true, final: true));
        Succeed(node, JobId(run, 1), Graph((4, [])));
        service.Tick();
        Assert.Equal("Queued", (await ReadRun(owner, run))["status"]!.ToString());
        foreach (var reason in Objections[..3]) await Object(owner, node, run, 4, reason);
        var second = await ReadRun(owner, run);
        Assert.Equal(["first policy", "round policy Issue 4"], Releases(second));
        Assert.Equal(4, Steps(second, "work").Length);
        await Accept(owner, node, run, 4);
        Merge(node, Latest(await ReadRun(owner, run), 4, "integrate"), Merged);
        service.Tick();
        var checking = await ReadRun(owner, run);
        Succeed(node, Latest(checking, null, "verify"), Verdict());
        service.Tick();
        var done = await ReadRun(owner, run);
        Assert.Equal("Succeeded", done["status"]!.ToString());
        Assert.Equal(["first policy", "round policy Issue 4", "final policy"], Releases(done));
        // Every rejection still stands, and nobody had to step in.
        Assert.Equal(3, Steps(done, "review").Count(t => t["check"]!["outcome"]!.ToString() == "rejected"));
        Assert.Equal(0, (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{run["id"]}/score"))!["interventions"]!.GetValue<int>());
    }

    // AC3
    [Fact]
    public async Task A_repeated_objection_or_a_spent_allowance_waits_for_the_owner_while_other_work_goes_on()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var run = await Start(owner, ReleasingPlan(rounds: 1, first: true));
        Succeed(node, JobId(run, 1), Graph((4, []), (5, []), (6, [])));
        service.Tick();
        await Object(owner, node, run, 4, "The negative boundary case is missing in line 12.");
        await Object(owner, node, run, 4, "Still missing: the negative boundary case (line 14).");
        foreach (var reason in Objections[..6]) await Object(owner, node, run, 5, reason);
        var active = await ReadRun(owner, run);
        Assert.Equal("Queued", active["status"]!.ToString());
        Assert.Equal(["repeated", "rounds"], Batch(active)["held"]!.AsArray().Select(t => t!["check"]!["because"]!.ToString()));
        Assert.Equal((2, 6), (Steps(active, "work").Count(t => t["id"]!.GetValue<int>() == 4), Steps(active, "work").Count(t => t["id"]!.GetValue<int>() == 5)));
        var notice = (await owner.GetFromJsonAsync<JsonArray>($"{Url}/{run["id"]}/notices"))!.First(n => n!["kind"]!.ToString() == "held")!;
        Assert.Equal(("Retry 3 · Issue 4", "repeated", true), (notice["step"]!.ToString(), notice["cause"]!.ToString(), notice["busy"]!.GetValue<bool>()));
        Assert.Contains("Still missing", notice["text"]!.ToString());

        // The owner releases them while issue 6 is still worked on.
        (await owner.PostAsync($"{Url}/{run["id"]}/tasks/1/approve", null)).EnsureSuccessStatusCode();
        var released = await ReadRun(owner, run);
        Assert.Null(Batch(released)["held"]);
        Assert.Contains("round owner Retry 3 · Issue 4", Releases(released));
        Assert.Equal(3, Steps(released, "work").Count(t => t["id"]!.GetValue<int>() == 4));
    }

    // AC4, AC5
    [Fact]
    public async Task A_cancelled_task_and_a_failed_final_check_always_need_the_owner()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var run = await Start(owner, ReleasingPlan(rounds: 5, first: true, final: true));
        Succeed(node, JobId(run, 1), Graph((4, [])));
        service.Tick();
        node.Services.GetRequiredService<LocalLedger>().Record(new JobCancelled { JobId = Latest(await ReadRun(owner, run), 4, "work") });
        service.Tick();
        Assert.Equal("Needs review", (await ReadRun(owner, run))["status"]!.ToString());
        (await owner.PostAsync($"{Url}/{run["id"]}/tasks/1/approve", null)).EnsureSuccessStatusCode();
        await Accept(owner, node, run, 4);
        Merge(node, Latest(await ReadRun(owner, run), 4, "integrate"), Merged);
        service.Tick();
        Succeed(node, Latest(await ReadRun(owner, run), null, "verify"), Redo("The build fails on a clean checkout."));
        service.Tick();
        var held = await ReadRun(owner, run);
        Assert.Equal("Needs review", held["status"]!.ToString());
        Assert.Equal("rejected", Batch(held)["tasks"]![0]!["check"]!["because"]!.ToString());
    }

    // AC1
    [Fact]
    public async Task Nothing_is_released_by_default_and_the_final_check_needs_merging()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var run = await Start(owner, ReleasingPlan());
        Succeed(node, JobId(run, 1), Graph((4, [])));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Equal("Needs review", (await ReadRun(owner, run))["status"]!.ToString());
        (await owner.PostAsync($"{Url}/{run["id"]}/tasks/1/approve", null)).EnsureSuccessStatusCode();
        Assert.Equal(["first owner"], Releases(await ReadRun(owner, run)));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, ReleasingPlan(rounds: 6))).StatusCode);
        var unmerged = ReleasingPlan(final: true);
        unmerged["definition"]!["unattended"]!["integrate"] = false;
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, unmerged)).StatusCode);
    }

    [Theory]
    [InlineData("Handle negative numbers.", "Negative numbers aren't handled; handle negative numbers in add().", true)]
    [InlineData("Handle negative numbers.", "Missing documentation for exported function.", false)]
    [InlineData(null, "Handle negative numbers.", false)]
    [InlineData("Conflict in src/add.ts at 3f2a91c.", "Conflict in src/add.ts at 88b01de.", true)]
    public void Rejections_are_compared_by_what_they_say(string? before, string now, bool same) =>
        Assert.Equal(same, HoldReasons.Same(before, now));
}
