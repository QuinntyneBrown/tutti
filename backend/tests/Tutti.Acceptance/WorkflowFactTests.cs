// Traces to: L2-294, L2-295 AC3
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Storage;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class WorkflowFactTests
{
    private const string Url = "/api/workflows";

    private static async Task<JsonObject> Row(WorkingNode node, Guid run) =>
        (await node.Client.GetFromJsonAsync<JsonArray>(Url))!.Single(r => r!["id"]!.GetValue<Guid>() == run)!.AsObject();

    private static JsonObject Titled(JsonObject card, string title)
    {
        card["title"] = title;
        return card;
    }

    private static JsonObject Pause(int id, string title, params int[] after)
    {
        var card = Titled(Card(id, after), title);
        card["kind"] = "pause";
        return card;
    }

    private static JsonObject Nested(int id, JsonObject definition, params int[] after)
    {
        var card = Titled(Card(id, after), "Nested checks");
        (card["kind"], card["prompt"], card["workflow"]) = ("workflow", "", definition);
        return card;
    }

    private static async Task<Guid> SaveAsync(WorkingNode node, JsonObject definition)
    {
        var id = Guid.NewGuid();
        await node.PostAsync($"{Url}/templates", new { id, definition, revision = 0 });
        return id;
    }

    // AC1, AC2, AC3: progress and the waiting step while it waits, then how long it took.
    [Fact]
    public async Task A_run_says_how_far_it_is_where_it_waits_and_when_it_ended()
    {
        await using var node = await WorkingNode.StartAsync();
        var run = await node.RunAsync(Card(1), Pause(2, "Check the invoice", 1), Card(3, 2));
        await node.UntilAsync(run, "Paused");
        var row = await Row(node, run);
        Assert.Equal((1, 2), (row["ended"]!.GetValue<int>(), row["count"]!.GetValue<int>()));
        Assert.Equal("Check the invoice", row["step"]!.GetValue<string>());
        Assert.Null(row["cause"]);
        Assert.Null(row["endedAt"]);

        await node.PostAsync($"{Url}/{run}/pauses/2/continue");
        await node.UntilAsync(run, "Succeeded");
        row = await Row(node, run);
        Assert.Equal(2, row["ended"]!.GetValue<int>());
        Assert.Null(row["step"]);
        Assert.Equal((await node.JobAsync(run, 3)).CompletedAt, row["endedAt"]!.GetValue<DateTimeOffset>());
        var score = await node.GetAsync($"{Url}/{run}/score");
        Assert.Equal(score["elapsedMs"]!.GetValue<long>(),
            (long)(row["endedAt"]!.GetValue<DateTimeOffset>() - row["createdAt"]!.GetValue<DateTimeOffset>()).TotalMilliseconds, 1.0);
    }

    // AC1, AC3: the step that failed inside a nested workflow, but not one that the run could go on without.
    [Fact]
    public async Task A_failed_run_names_the_step_that_failed_and_why()
    {
        await using var node = await WorkingNode.StartAsync();
        var optional = Titled(Card(1), "Optional look");
        optional["onFailure"] = "continue";
        var good = Answers("TUTTI_OK\ndone");
        var bad = Answers("TUTTI_FAILED\nMissing template");
        node.Agent.Script = (request, token) => (request.Arguments[1].EndsWith("Step 1.", StringComparison.Ordinal) || request.Arguments[1].EndsWith("Step 7.", StringComparison.Ordinal) ? bad : good)(request, token);
        var run = await node.RunAsync(optional, Nested(2, Definition(Card(6), Titled(Card(7, 6), "Collect totals")), 1));
        await node.UntilAsync(run, "Failed", TimeSpan.FromSeconds(1));
        var row = await Row(node, run);
        Assert.Equal("Collect totals", row["step"]!.GetValue<string>());
        Assert.Equal("reported-blocker", row["cause"]!.GetValue<string>());
        Assert.Equal((3, 3), (row["ended"]!.GetValue<int>(), row["count"]!.GetValue<int>()));
        Assert.NotNull(row["endedAt"]);
    }

    // AC4, AC5: runs keep their template, and a template knows its latest run.
    [Fact]
    public async Task A_run_keeps_the_template_it_came_from()
    {
        await using var node = await WorkingNode.StartAsync();
        var looped = Card(1);
        looped["loop"] = new JsonObject { ["interval"] = "every minute", ["seconds"] = 60, ["scope"] = "workflow" };
        var template = await SaveAsync(node, Definition(Card(1)));
        var repeating = await SaveAsync(node, Definition(looped));
        async Task<JsonObject> Template(Guid id) =>
            (await node.Client.GetFromJsonAsync<JsonArray>($"{Url}/templates"))!.Single(t => t!["id"]!.GetValue<Guid>() == id)!.AsObject();
        Assert.Null((await Template(template))["lastRun"]);

        var run = Guid.NewGuid();
        await node.PostAsync(Url, new { id = run, definition = Definition(Card(1), Card(2, 1)), templateId = template });
        await node.UntilAsync(run, "Succeeded");
        Assert.Equal(template, (await Row(node, run))["templateId"]!.GetValue<Guid>());
        Assert.Equal(template, (await node.RunDetailAsync(run))["templateId"]!.GetValue<Guid>());
        var last = (await Template(template))["lastRun"]!;
        Assert.Equal((run, "Succeeded"), (last["id"]!.GetValue<Guid>(), last["status"]!.GetValue<string>()));

        await node.PostAsync("/api/schedules", new { startAt = node.Time.GetUtcNow().AddMinutes(5), definition = Definition(Card(1)), templateId = template });
        await node.EventuallyAsync(async () => (await Template(template))["lastRun"]!["id"]!.GetValue<Guid>() != run, TimeSpan.FromSeconds(30));

        await node.PostAsync(Url, new { id = Guid.NewGuid(), definition = Definition(looped.DeepClone().AsObject()), templateId = repeating });
        await node.EventuallyAsync(async () => (await node.Client.GetFromJsonAsync<JsonArray>(Url))!
            .Count(r => r!["templateId"]?.GetValue<Guid>() == repeating) == 2, TimeSpan.FromSeconds(5));

        (await node.Client.DeleteAsync($"{Url}/templates/{template}?revision=1")).EnsureSuccessStatusCode();
        Assert.Equal(template, (await Row(node, run))["templateId"]!.GetValue<Guid>());
    }

    // AC2, AC6: a run without a template has the other facts, and one that was stopped before any job ended has no end.
    [Fact]
    public async Task A_run_without_a_template_still_has_its_facts()
    {
        await using var node = await WorkingNode.StartAsync();
        var run = await node.RunAsync(Pause(1, "Approve the start"), Card(2, 1));
        await node.UntilAsync(run, "Paused");
        Assert.Equal("Approve the start", (await Row(node, run))["step"]!.GetValue<string>());
        await node.PostAsync($"{Url}/{run}/stop");
        await node.UntilAsync(run, "Cancelled");
        var row = await Row(node, run);
        Assert.Null(row["templateId"]);
        Assert.Null(row["endedAt"]);
        Assert.Equal(0, row["ended"]!.GetValue<int>());
        Assert.Null(row["step"]);
    }

    // L2-295 AC3: a dismissed failure stays dismissed until its step fails again.
    [Fact]
    public async Task A_dismissed_failure_comes_back_when_the_step_fails_again()
    {
        await using var node = await WorkingNode.StartAsync();
        node.Agent.Script = Answers("TUTTI_FAILED\nMissing template");
        var run = await node.RunAsync(Card(1));
        await node.UntilAsync(run, "Failed");
        Assert.Null((await Row(node, run))["dismissed"]);

        await node.PostAsync($"{Url}/{run}/dismiss");
        await node.PostAsync($"{Url}/{run}/dismiss");
        var row = await Row(node, run);
        Assert.True(row["dismissed"]!.GetValue<bool>());
        Assert.Equal("Failed", row["status"]!.GetValue<string>());

        node.Time.Advance(TimeSpan.FromMinutes(1));
        await node.PostAsync($"{Url}/{run}/resume");
        await node.UntilAsync(run, "Failed");
        Assert.Null((await Row(node, run))["dismissed"]);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await node.Client.PostAsync($"{Url}/{Guid.NewGuid()}/dismiss", null)).StatusCode);
    }
}
