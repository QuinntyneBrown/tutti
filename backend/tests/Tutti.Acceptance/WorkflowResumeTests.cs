// Traces to: L2-275
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>The owner continues a failed run from where it stopped (L2-275).</summary>
public sealed class WorkflowResumeTests
{
    /// <summary>Steps whose prompt contains one of these texts report a blocker; the others succeed.</summary>
    private static void FailOn(WorkingNode node, params string[] texts) => node.Agent.Script = (request, ct) =>
        Answers(texts.Any(t => request.Arguments[1].EndsWith(t, StringComparison.Ordinal)) ? "TUTTI_FAILED\nThe database is missing." : "TUTTI_OK\ndone")(request, ct);

    private static JsonArray Jobs(JsonObject run) => run["jobs"]!.AsArray();
    private static Guid JobId(JsonObject run, int card) => Jobs(run).Single(j => j!["cardId"]!.GetValue<int>() == card)!["jobId"]!.GetValue<Guid>();
    private static async Task<JsonObject> PlanAsync(WorkingNode node, Guid run) => await node.GetAsync($"/api/workflows/{run}/resume");

    private static async Task<JsonObject> ResumeAsync(WorkingNode node, Guid run, object? body = null)
    {
        var response = await node.Client.PostAsJsonAsync($"/api/workflows/{run}/resume", body ?? new { });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    // AC1, AC2, AC6
    [Fact]
    public async Task Failed_steps_and_those_cancelled_because_of_them_run_again_and_results_stay()
    {
        await using var node = await StartAsync();
        FailOn(node, "Step 2.");
        var run = await node.RunAsync(Card(1), Card(2, 1), Card(3, 2), Card(4, 3), Card(5, 1));
        await node.UntilAsync(run, "Failed");
        await node.EventuallyAsync(async () => (await node.JobAsync(run, 5)).Status == JobStatus.Succeeded);
        var before = await node.RunDetailAsync(run);

        var plan = await PlanAsync(node, run);
        var step = Assert.Single(plan["steps"]!.AsArray())!;
        Assert.Equal(("Job 2", "Step 2.", "failed", "reported-blocker", "The database is missing."), (step["title"]!.GetValue<string>(),
            step["prompt"]!.GetValue<string>(), step["state"]!.GetValue<string>(), step["cause"]!.GetValue<string>(), step["summary"]!.GetValue<string>()));
        Assert.Equal(["Job 3", "Job 4"], plan["blocked"]!.AsArray().Select(b => b!["title"]!.GetValue<string>()));
        var notice = Assert.Single(JsonNode.Parse(await node.Client.GetStringAsync($"/api/workflows/{run}/notices"))!.AsArray())!;
        Assert.Equal(("failed", "Job 2", 2), (notice["kind"]!.GetValue<string>(), notice["step"]!.GetValue<string>(), notice["jobs"]!.GetValue<int>()));

        FailOn(node);
        var runs = node.Agent.Runs.Count;
        await ResumeAsync(node, run);
        await node.UntilAsync(run, "Succeeded");

        var after = await node.RunDetailAsync(run);
        foreach (var card in new[] { 1, 5 }) Assert.Equal(JobId(before, card), JobId(after, card));
        foreach (var card in new[] { 2, 3, 4 }) Assert.NotEqual(JobId(before, card), JobId(after, card));
        Assert.Equal(runs + 3, node.Agent.Runs.Count);
        // The new job is the run's own: its rules, dependencies and history.
        var again = await node.JobAsync(run, 2);
        Assert.Equal(($"workflow:{again.JobId:N}", JobId(before, 2)), (again.Draft.DedupKey, again.RetryOf!.Value));
        Assert.Equal([JobId(before, 1)], again.Draft.DependsOn);
        Assert.Equal([again.JobId], (await node.JobAsync(run, 3)).Draft.DependsOn);
        Assert.Equal(JobStatus.Failed, node.Ledger.GetJob(JobId(before, 2))!.Status);
        var replaced = after["resumes"]!.AsArray().Single()!["steps"]!.AsArray();
        Assert.Contains(replaced, r => r!["was"]!.GetValue<Guid>() == JobId(before, 2) && r["jobId"]!.GetValue<Guid>() == again.JobId);
        // It counts as the owner's work, and the failure stays in the score.
        var score = await node.GetAsync($"/api/workflows/{run}/score");
        Assert.Equal((5, 1, 1), (score["jobsCompleted"]!.GetValue<int>(), score["interventions"]!.GetValue<int>(), score["causes"]!["reported-blocker"]!.GetValue<int>()));
    }

    // AC3
    [Fact]
    public async Task An_edited_prompt_is_used_and_recorded()
    {
        await using var node = await StartAsync();
        FailOn(node, "Step 1.");
        var run = await node.RunAsync(Card(1), Card(2, 1));
        await node.UntilAsync(run, "Failed");
        var was = JobId(await node.RunDetailAsync(run), 1);
        foreach (var prompt in new[] { " ", new string('x', 65_537) })
        {
            var refused = await node.Client.PostAsJsonAsync($"/api/workflows/{run}/resume", new { steps = new[] { new { jobId = was, prompt } } });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }
        await ResumeAsync(node, run, new { steps = new[] { new { jobId = was, prompt = "Create the database first." } } });
        await node.UntilAsync(run, "Succeeded");
        var detail = await node.RunDetailAsync(run);
        Assert.Equal("Create the database first.", (await node.JobAsync(run, 1)).Draft.Prompt);
        Assert.Equal("Create the database first.", detail["definition"]!["cards"]![0]!["prompt"]!.GetValue<string>());
        Assert.True(detail["resumes"]![0]!["steps"]!.AsArray().Single(s => s!["was"]!.GetValue<Guid>() == was)!["promptEdited"]!.GetValue<bool>());
        Assert.Equal("Step 1.", node.Ledger.GetJob(was)!.Draft.Prompt);
    }

    // AC4: requests that repeat or arrive together
    [Fact]
    public async Task Repeated_and_concurrent_requests_create_no_duplicates()
    {
        await using var node = await StartAsync();
        FailOn(node, "Step 1.");
        var run = await node.RunAsync(Card(1), Card(2, 1));
        await node.UntilAsync(run, "Failed");
        var was = JobId(await node.RunDetailAsync(run), 1);
        node.Agent.Streaming = async (_, _, ct) => { await Task.Delay(Timeout.Infinite, ct); return new AgentRunResult(0, false); };
        var body = new { steps = new[] { new { jobId = was } } };
        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ResumeAsync(node, run, body)));
        await ResumeAsync(node, run);
        Assert.Single(answers.Select(a => JobId(a, 1)).Distinct());
        Assert.Single((await node.RunDetailAsync(run))["resumes"]!.AsArray());
        var unknown = await node.Client.PostAsJsonAsync($"/api/workflows/{run}/resume", new { steps = new[] { new { jobId = Guid.NewGuid() } } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await node.Client.PostAsJsonAsync($"/api/workflows/{Guid.NewGuid()}/resume", new { })).StatusCode);
    }

    // AC5
    [Fact]
    public async Task Steps_the_owner_cancelled_stay_cancelled_unless_chosen()
    {
        await using var node = await StartAsync(accepting: false);
        FailOn(node, "Step 1.");
        var run = await node.RunAsync(Card(1), Card(2), Card(3, 2), Card(4, 1, 2));
        var cancelled = JobId(await node.RunDetailAsync(run), 2);
        await node.PostAsync($"/api/jobs/{cancelled}/cancel");
        await node.SetAsync(new { accepting = true });
        await node.UntilAsync(run, "Failed");
        var plan = await PlanAsync(node, run);
        Assert.Equal(["failed", "cancelled"], plan["steps"]!.AsArray().Select(s => s!["state"]!.GetValue<string>()));
        Assert.Equal([1, 2], plan["blocked"]!.AsArray().Select(b => b!["by"]!.AsArray().Count));

        FailOn(node);
        await ResumeAsync(node, run);
        await node.UntilAsync(run, "Cancelled");
        Assert.Equal(cancelled, JobId(await node.RunDetailAsync(run), 2));
        Assert.Equal((JobStatus.Succeeded, JobStatus.Cancelled, JobStatus.Cancelled),
            ((await node.JobAsync(run, 1)).Status, (await node.JobAsync(run, 3)).Status, (await node.JobAsync(run, 4)).Status));

        await ResumeAsync(node, run, new { steps = new[] { new { jobId = cancelled } } });
        await node.UntilAsync(run, "Succeeded");
    }

    // AC4: nested workflows and pauses
    [Fact]
    public async Task A_step_inside_a_nested_workflow_resumes_from_either_page_and_the_later_pause_waits_again()
    {
        await using var node = await StartAsync();
        FailOn(node, "Step 11.");
        var nested = new JsonObject
        {
            ["id"] = 2, ["title"] = "Inner", ["kind"] = "workflow", ["prompt"] = "", ["x"] = 40, ["y"] = 44, ["after"] = new JsonArray(1),
            ["workflow"] = new JsonObject { ["title"] = "Inner", ["cards"] = new JsonArray(Card(11), Card(12, 11)) },
        };
        var pause = new JsonObject { ["id"] = 3, ["title"] = "Look", ["kind"] = "pause", ["prompt"] = "Look at it.", ["x"] = 60, ["y"] = 44, ["after"] = new JsonArray(2) };
        var run = await node.RunAsync(Card(1), nested, pause, Card(4, 3));
        await node.UntilAsync(run, "Failed");
        await node.EventuallyAsync(async () => (await node.RunDetailAsync(run))["pauses"]![0]!["status"]!.GetValue<string>() == "Cancelled");
        var inner = (await node.RunDetailAsync(run))["subRuns"]![0]!["runId"]!.GetValue<Guid>();
        Assert.Equal("Job 11", (await PlanAsync(node, run))["steps"]!.AsArray().Single()!["title"]!.GetValue<string>());
        Assert.Equal(2, (await PlanAsync(node, run))["blocked"]!.AsArray().Count);

        FailOn(node);
        await ResumeAsync(node, inner); // from the nested run's own page
        await node.UntilAsync(run, "Paused");
        var first = await node.JobAsync(run, 1);
        Assert.Equal([first.JobId], (await node.JobAsync(inner, 11)).Draft.DependsOn);
        await node.PostAsync($"/api/workflows/{run}/pauses/3/continue");
        await node.UntilAsync(run, "Succeeded");
        Assert.Equal(first.JobId, (await node.JobAsync(run, 1)).JobId);
    }

    // AC2, AC4: generated jobs
    [Fact]
    public async Task Generated_jobs_and_lists_resume_too()
    {
        await using var node = await StartAsync();
        var plan = """{"tasks":[{"title":"A","kind":"review","prompt":"Task A."},{"title":"B","kind":"review","prompt":"Task B."}]}""";
        var (listOk, bOk) = (false, false);
        node.Agent.Script = (request, ct) => Answers(request.Arguments[1].EndsWith("Step 1.", StringComparison.Ordinal)
            ? listOk ? plan : """{"failure":"No access."}"""
            : request.Arguments[1].EndsWith("Task B.", StringComparison.Ordinal) && !bOk ? "TUTTI_FAILED\nNo." : "TUTTI_OK\ndone")(request, ct);
        var generator = Card(1);
        generator["generation"] = "auto";
        var run = await node.RunAsync(generator, Card(2, 1));
        await node.UntilAsync(run, "Failed");

        listOk = true;
        await ResumeAsync(node, run); // the list's own job
        await node.EventuallyAsync(async () => (await node.RunDetailAsync(run))["taskLists"]!.AsArray() is [{ } list] &&
            list["tasks"]!.AsArray().Count == 2 && list["tasks"]!.AsArray().All(t => t!["status"]?.GetValue<string>() is "Succeeded" or "Failed"));
        var before = (await node.RunDetailAsync(run))["taskLists"]![0]!["tasks"]!.AsArray().Select(t => t!["jobId"]!.GetValue<Guid>()).ToArray();
        Assert.Equal("B", (await PlanAsync(node, run))["steps"]!.AsArray().Single()!["title"]!.GetValue<string>());

        bOk = true;
        await ResumeAsync(node, run);
        await node.UntilAsync(run, "Succeeded");
        var tasks = (await node.RunDetailAsync(run))["taskLists"]![0]!["tasks"]!.AsArray();
        Assert.Equal(before[0], tasks[0]!["jobId"]!.GetValue<Guid>());
        var b = node.Ledger.GetJob(tasks[1]!["jobId"]!.GetValue<Guid>())!;
        Assert.Equal((before[1], $"workflow:{b.JobId:N}"), (b.RetryOf!.Value, b.Draft.DedupKey));
    }

    // AC4: loops
    [Fact]
    public async Task A_repeat_resumes_and_later_repeats_use_the_edited_prompt()
    {
        await using var node = await StartAsync();
        var looped = Card(1);
        looped["loop"] = new JsonObject { ["interval"] = "1 hour", ["seconds"] = 3600, ["scope"] = "branch" };
        var definition = Definition(looped, Card(2, 1));
        var run = await node.RunDefinitionAsync(definition);
        await node.UntilAsync(run, "Succeeded");

        async Task<Guid> NextAsync(Guid after)
        {
            Guid last = default;
            await node.EventuallyAsync(async () => (last = JsonNode.Parse(await node.Client.GetStringAsync("/api/workflows"))!
                .AsArray()[0]!["id"]!.GetValue<Guid>()) != after, TimeSpan.FromMinutes(5));
            return last;
        }
        FailOn(node, "Step 1.");
        var repeat = await NextAsync(run);
        await node.UntilAsync(repeat, "Failed");
        await ResumeAsync(node, repeat, new { steps = new[] { new { jobId = JobId(await node.RunDetailAsync(repeat), 1), prompt = "Step 1, but better." } } });
        await node.UntilAsync(repeat, "Succeeded");

        var third = await NextAsync(repeat);
        await node.UntilAsync(third, "Succeeded");
        Assert.Equal("Step 1, but better.", (await node.JobAsync(third, 1)).Draft.Prompt);
    }

    [Fact]
    public async Task A_client_cannot_resume_a_run()
    {
        await using var node = await StartAsync();
        using var anonymous = node.Node.CreateClient();
        var response = await anonymous.PostAsJsonAsync($"/api/workflows/{Guid.NewGuid()}/resume", new { });
        Assert.False(response.IsSuccessStatusCode);
        Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
    }
}
