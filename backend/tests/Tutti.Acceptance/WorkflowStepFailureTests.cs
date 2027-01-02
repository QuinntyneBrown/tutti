// Traces to: L2-276
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>What follows a step that failed (L2-276).</summary>
public sealed class WorkflowStepFailureTests
{
    private static JsonObject With(JsonObject card, string policy)
    {
        card["onFailure"] = policy;
        return card;
    }

    private static void FailOn(WorkingNode node, Func<string, bool> fails) => node.Agent.Script = (request, ct) =>
        Answers(fails(request.Arguments[1]) ? "TUTTI_FAILED\nThe database is missing." : "TUTTI_OK\ndone")(request, ct);

    private static string Status(JsonObject run, int card) =>
        run["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == card)!["status"]!.GetValue<string>();

    // AC1, AC2, AC4
    [Fact]
    public async Task A_run_goes_on_without_an_optional_step_and_says_so()
    {
        await using var node = await StartAsync();
        FailOn(node, p => p.EndsWith("Step 2.", StringComparison.Ordinal));
        var run = await node.RunAsync(Card(1), With(Card(2, 1), "continue"), Card(3, 1, 2), Card(4, 3));
        await node.UntilAsync(run, "Completed with gaps", TimeSpan.FromSeconds(10));
        var detail = await node.RunDetailAsync(run);
        Assert.Equal(["Succeeded", "Skipped", "Succeeded", "Succeeded"], Enumerable.Range(1, 4).Select(i => Status(detail, i)));
        var next = await node.JobAsync(run, 3);
        Assert.Contains("Input is missing", next.Draft.Prompt);
        Assert.Contains("- Step 2, \"Job 2\": reported-blocker: The database is missing.", next.Draft.Prompt);
        Assert.EndsWith("Step 3.", next.Draft.Prompt);
        Assert.Equal([(await node.JobAsync(run, 1)).JobId], next.Draft.DependsOn);
        Assert.DoesNotContain("Input is missing", (await node.JobAsync(run, 4)).Draft.Prompt);
        var notice = Assert.Single(JsonNode.Parse(await node.Client.GetStringAsync($"/api/workflows/{run}/notices"))!.AsArray())!;
        Assert.Equal(("gaps", "Job 2"), (notice["kind"]!.GetValue<string>(), notice["steps"]![0]!.GetValue<string>()));
        Assert.Equal("Completed with gaps", JsonNode.Parse(await node.Client.GetStringAsync("/api/workflows"))![0]!["status"]!.GetValue<string>());
        Assert.Empty((await node.GetAsync($"/api/workflows/{run}/resume"))["steps"]!.AsArray());
    }

    // AC3
    [Fact]
    public async Task A_repair_job_stands_in_for_the_failed_step()
    {
        await using var node = await StartAsync();
        FailOn(node, p => p.EndsWith("Step 1.", StringComparison.Ordinal) && !p.Contains("An earlier job", StringComparison.Ordinal));
        var run = await node.RunAsync(With(Card(1), "repair"), Card(2, 1));
        await node.UntilAsync(run, "Succeeded");
        var repair = await node.JobAsync(run, 1);
        Assert.Equal("Repair · Job 1", repair.Draft.Title);
        Assert.Contains("An earlier job with this assignment failed (reported-blocker: The database is missing.)", repair.Draft.Prompt);
        Assert.EndsWith("Step 1.", repair.Draft.Prompt);
        Assert.Equal([repair.JobId], (await node.JobAsync(run, 2)).Draft.DependsOn);
        var history = (await node.RunDetailAsync(run))["resumes"]!.AsArray().Single()!["steps"]!.AsArray().Single()!;
        Assert.True(history["repair"]!.GetValue<bool>());
        Assert.Equal(JobStatus.Failed, node.Ledger.GetJob(history["was"]!.GetValue<Guid>())!.Status);
        // Nobody stepped in, and the failure is still counted.
        var score = await node.GetAsync($"/api/workflows/{run}/score");
        Assert.Equal((0, 1), (score["interventions"]!.GetValue<int>(), score["causes"]!["reported-blocker"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Only_one_repair_is_tried_and_then_the_branch_stops()
    {
        await using var node = await StartAsync();
        FailOn(node, p => p.EndsWith("Step 1.", StringComparison.Ordinal));
        var run = await node.RunAsync(With(Card(1), "repair"), Card(2, 1), Card(3));
        await node.UntilAsync(run, "Failed");
        await node.EventuallyAsync(async () => Status(await node.RunDetailAsync(run), 2) == "Blocked");
        Assert.Single((await node.RunDetailAsync(run))["resumes"]!.AsArray());
        // The owner can still resume it, and that gets a repair of its own.
        FailOn(node, _ => false);
        (await node.Client.PostAsJsonAsync($"/api/workflows/{run}/resume", new { })).EnsureSuccessStatusCode();
        await node.UntilAsync(run, "Succeeded");
    }

    // AC1, AC4: nested workflows and pauses hand on what is missing
    [Fact]
    public async Task Gaps_reach_past_a_pause_and_out_of_a_nested_workflow()
    {
        await using var node = await StartAsync();
        FailOn(node, p => p.EndsWith("Step 11.", StringComparison.Ordinal) || p.EndsWith("Step 21.", StringComparison.Ordinal));
        JsonObject Nested(int id, JsonNode card, params int[] after) => new()
        {
            ["id"] = id, ["title"] = $"Inner {id}", ["kind"] = "workflow", ["prompt"] = "", ["x"] = 40, ["y"] = 44,
            ["after"] = new JsonArray([.. after.Select(a => (JsonNode)a)]), ["workflow"] = new JsonObject { ["title"] = "Inner", ["cards"] = new JsonArray(card) },
        };
        var pause = new JsonObject { ["id"] = 3, ["title"] = "Look", ["kind"] = "pause", ["prompt"] = "Look.", ["x"] = 60, ["y"] = 44, ["after"] = new JsonArray(1, 2) };
        var run = await node.RunAsync(Nested(1, With(Card(11), "continue")), With(Nested(2, Card(21)), "continue"), pause, Card(4, 3));
        await node.UntilAsync(run, "Paused", TimeSpan.FromSeconds(10));
        await node.PostAsync($"/api/workflows/{run}/pauses/3/continue");
        await node.UntilAsync(run, "Completed with gaps");
        var last = (await node.JobAsync(run, 4)).Draft.Prompt;
        Assert.Contains("- Step 1, \"Inner 1\": some of its steps were skipped", last);
        Assert.Contains("- Step 2, \"Inner 2\"", last);
        var notice = JsonNode.Parse(await node.Client.GetStringAsync($"/api/workflows/{run}/notices"))!.AsArray().Single(n => n!["kind"]!.GetValue<string>() == "gaps")!;
        Assert.Equal(["Job 11", "Inner 2"], notice["steps"]!.AsArray().Select(s => s!.GetValue<string>()));
    }

    // AC3: the marker lines that Tutti reads stay first
    [Fact]
    public async Task A_job_that_creates_a_list_can_be_repaired()
    {
        await using var node = await StartAsync();
        node.Agent.Script = (request, ct) => Answers(request.Arguments[1].EndsWith("Task A.", StringComparison.Ordinal) ? "TUTTI_OK\ndone"
            : request.Arguments[1].Contains("An earlier job", StringComparison.Ordinal)
                ? """{"tasks":[{"title":"A","prompt":"Task A."}]}""" : """{"failure":"No access."}""")(request, ct);
        var generator = With(Card(1), "repair");
        generator["generation"] = "auto";
        var run = await node.RunAsync(generator, Card(2));
        await node.EventuallyAsync(async () => (await node.RunDetailAsync(run))["taskLists"]!.AsArray() is [{ } list] &&
            list["tasks"]!.AsArray() is [{ } task] && task["status"]?.GetValue<string>() == "Succeeded");
    }

    // AC5
    [Fact]
    public async Task The_choice_is_checked_and_travels_with_files()
    {
        await using var node = await StartAsync();
        FailOn(node, p => p.EndsWith("Step 1.", StringComparison.Ordinal));
        var plain = await node.RunAsync(Card(1), Card(2, 1));
        await node.UntilAsync(plain, "Failed");
        Assert.DoesNotContain("onFailure", await node.Client.GetStringAsync($"/api/workflows/{plain}"));

        var file = await node.Client.PostAsJsonAsync("/api/workflows/download", Definition(With(Card(1), "repair"), Card(2, 1)));
        var draft = await node.Client.PostAsync("/api/workflows/upload",
            new StringContent(await file.Content.ReadAsStringAsync(), System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal("repair", (await draft.Content.ReadFromJsonAsync<JsonObject>())!["cards"]![0]!["onFailure"]!.GetValue<string>());

        var pause = new JsonObject { ["id"] = 1, ["title"] = "Look", ["kind"] = "pause", ["prompt"] = "Look.", ["x"] = 60, ["y"] = 44, ["after"] = new JsonArray() };
        foreach (var card in new[] { With(Card(1), "ignore"), With(pause, "continue") })
        {
            var refused = await node.Client.PostAsJsonAsync("/api/workflows", new JsonObject { ["id"] = Guid.NewGuid(), ["definition"] = Definition(card) });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }
    }
}
