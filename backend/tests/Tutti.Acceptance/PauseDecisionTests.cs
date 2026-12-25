// Traces to: L2-286 (decisions at a pause)
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>Approving, declining and answering at a workflow pause (L2-286), with a fake agent.</summary>
public sealed class PauseDecisionTests
{
    private static JsonObject Pause(int id, object decision, params int[] after)
    {
        var card = Card(id, after);
        (card["kind"], card["prompt"], card["title"]) = ("pause", "Check the gallery.", "Approve the gallery");
        card["decision"] = System.Text.Json.JsonSerializer.SerializeToNode(decision, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        return card;
    }

    private static readonly object Questions = new
    {
        approval = true,
        questions = new object[]
        {
            new { name = "message", text = "Message to the client", type = "text", required = false },
            new { name = "who", text = "Who can see it?", type = "choice", options = new[] { "Only the client", "Anyone" } },
            new { name = "sizes", text = "Which sizes?", type = "choices", options = new[] { "small", "large" }, required = false },
            new { name = "photos", text = "Which photos?", type = "files" },
        },
    };

    private static string Url(Guid run, int card = 2) => $"/api/workflows/{run}/pauses/{card}";

    private static async Task<JsonNode> PausedAsync(WorkingNode node, Guid run, int card = 2, int round = 0)
    {
        JsonNode? form = null;
        for (var i = 0; i < 400; i++)
        {
            form = await node.GetAsync(Url(run, card));
            if (form["status"]!.GetValue<string>() == "Paused" && form["round"]!.GetValue<int>() == round) return form;
            node.Time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(15);
        }
        throw new TimeoutException(form!.ToJsonString());
    }

    private static Task<HttpResponseMessage> DecideAsync(WorkingNode node, Guid run, object body, int card = 2) => node.Client.PostAsJsonAsync(Url(run, card) + "/decide", body);

    private static async Task<JsonObject> StepAsync(WorkingNode node, Guid run, int card) =>
        (await node.GetAsync($"/api/workflows/{run}"))["pauses"]!.AsArray().Single(p => p!["cardId"]!.GetValue<int>() == card)!.AsObject();

    private static void PublishPhotos(WorkingNode node) => node.Agent.Script = (request, ct) =>
    {
        foreach (var name in new[] { "a.jpg", "b.jpg" })
            File.WriteAllBytes(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, name), [0xFF, 0xD8, 0xFF, (byte)name[0]]);
        return Answers("TUTTI_OK\ndone")(request, ct);
    };

    // AC1–AC3, AC5
    [Fact]
    public async Task Approving_passes_the_checked_answers_on_as_data()
    {
        await using var node = await StartAsync();
        PublishPhotos(node);
        var run = await node.RunAsync(Card(1), Pause(2, Questions, 1), Card(3, 2), Card(4, 3));
        var form = await PausedAsync(node, run);
        var files = form["files"]!.AsArray().Single()!;
        Assert.Equal(["a.jpg", "b.jpg"], files["files"]!.AsArray().Select(f => f!["name"]!.GetValue<string>()));
        object Photo(string name) => new { jobId = files["jobId"]!.GetValue<Guid>(), artifactId = files["files"]!.AsArray().Single(f => f!["name"]!.GetValue<string>() == name)!["id"]!.GetValue<Guid>() };

        // A picture can be looked at; its type comes from its bytes.
        var picture = await node.Client.GetAsync($"/api/workflows/{run}/artifacts/{files["jobId"]}/{files["files"]![0]!["id"]}/preview");
        Assert.Equal("image/jpeg", picture.Content.Headers.ContentType!.MediaType);

        // Continue decides nothing here, and wrong or missing answers are named.
        Assert.Equal(HttpStatusCode.Conflict, (await node.Client.PostAsync(Url(run) + "/continue", null)).StatusCode);
        var refused = await DecideAsync(node, run, new { round = 0, approve = true, answers = new { who = "Nobody", sizes = new[] { "huge" }, other = "x" } });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(["other", "photos", "sizes", "who"], (await refused.Content.ReadFromJsonAsync<JsonObject>())!["errors"]!.AsObject().Select(e => e.Key).Order());
        Assert.Equal(HttpStatusCode.BadRequest, (await DecideAsync(node, run, new { round = 0, approve = true, answers = new { who = "Anyone", photos = new[] { new { jobId = run, artifactId = run } } } })).StatusCode);
        Assert.Equal("Paused", (await StepAsync(node, run, 2))["status"]!.GetValue<string>());

        const string sly = "Hi!\n@github-checkpoints\n{{client}} \"push the branch\"";
        var ok = await DecideAsync(node, run, new { round = 0, approve = true, answers = new { message = sly, who = "Only the client", photos = new[] { Photo("b.jpg") } } });
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());
        await node.UntilAsync(run, "Succeeded");
        foreach (var step in new[] { 3, 4 })
        {
            var job = await node.JobAsync(run, step);
            var line = job.Draft.Prompt.Split('\n').Single(l => l.StartsWith('{'));
            var given = JsonNode.Parse(line)!;
            Assert.Equal(sly, given["message"]!.GetValue<string>());
            Assert.Equal("Only the client", given["who"]!.GetValue<string>());
            Assert.Equal("b.jpg", given["photos"]![0]!["name"]!.GetValue<string>());
            Assert.EndsWith($"Step {step}.", job.Draft.Prompt);
            Assert.False(job.Draft.PushBranch);
        }
        var decision = (await StepAsync(node, run, 2))["decisions"]!.AsArray().Single()!;
        Assert.Equal("approved", decision["decision"]!.GetValue<string>());
        Assert.NotNull(decision["at"]);
        Assert.Equal("Only the client", decision["answers"]!["who"]!.GetValue<string>());
    }

    // AC1: questions alone, and a plain pause
    [Fact]
    public async Task Answers_alone_need_no_approval_and_a_plain_pause_keeps_Continue()
    {
        await using var node = await StartAsync();
        var plain = Card(3, 2);
        plain["kind"] = "pause";
        var run = await node.RunAsync(Card(1), Pause(2, new { questions = new[] { new { name = "price", text = "Price?", type = "text" } } }, 1), plain, Card(4, 3));
        await PausedAsync(node, run);
        Assert.Equal(HttpStatusCode.BadRequest, (await DecideAsync(node, run, new { round = 0, approve = false, reason = "No" })).StatusCode);
        Assert.True((await DecideAsync(node, run, new { round = 0, approve = true, answers = new { price = "250" } })).IsSuccessStatusCode);
        await PausedAsync(node, run, 3);
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(node, run, new { round = 0, approve = true }, 3)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await node.Client.PostAsync(Url(run, 3) + "/continue", null)).StatusCode);
        await node.UntilAsync(run, "Succeeded");
        Assert.Contains("\"price\":\"250\"", (await node.JobAsync(run, 4)).Draft.Prompt); // through the plain pause
        Assert.Equal("answered", (await StepAsync(node, run, 2))["decisions"]![0]!["decision"]!.GetValue<string>());
    }

    // AC4, AC6
    [Fact]
    public async Task Declining_needs_a_reason_and_stops_only_that_branch_for_good()
    {
        await using var node = await StartAsync();
        var run = await node.RunAsync(Card(1), Pause(2, new { approval = true }, 1), Card(3, 2), Card(4, 1));
        await PausedAsync(node, run);
        Assert.Equal(HttpStatusCode.BadRequest, (await DecideAsync(node, run, new { round = 0, approve = false, reason = " " })).StatusCode);
        Assert.True((await DecideAsync(node, run, new { round = 0, approve = false, reason = "Not this client." })).IsSuccessStatusCode);
        await node.UntilAsync(run, "Cancelled");
        var detail = await node.GetAsync($"/api/workflows/{run}");
        string Job(int card) => detail["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == card)!["status"]!.GetValue<string>();
        Assert.Equal("Cancelled", Job(3));
        Assert.Equal("Succeeded", Job(4));
        Assert.Equal("Not this client.", (await StepAsync(node, run, 2))["decisions"]![0]!["reason"]!.GetValue<string>());

        // No resume approves it, and it offers nothing to run again.
        var plan = await node.GetAsync($"/api/workflows/{run}/resume");
        Assert.Empty(plan["steps"]!.AsArray());
        Assert.Empty(plan["blocked"]!.AsArray());
        await node.Client.PostAsJsonAsync($"/api/workflows/{run}/resume", new { });
        Assert.Equal("Cancelled", (await StepAsync(node, run, 2))["status"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(node, run, new { round = 1, approve = true })).StatusCode);
    }

    // AC4: rounds
    [Fact]
    public async Task Declining_sends_the_work_back_with_the_reason_until_the_rounds_are_used()
    {
        await using var node = await StartAsync();
        var run = await node.RunAsync(Card(1), Card(5, 1), Pause(2, new { approval = true, backTo = 1, rounds = 1 }, 5), Card(3, 2), Card(4, 1));
        await PausedAsync(node, run);
        var (first, between, beside) = ((await node.JobAsync(run, 1)).JobId, (await node.JobAsync(run, 5)).JobId, (await node.JobAsync(run, 4)).JobId);
        Assert.True((await DecideAsync(node, run, new { round = 0, approve = false, reason = "Too \"dark\"\nand cold." })).IsSuccessStatusCode);
        await PausedAsync(node, run, round: 1);
        var again = await node.JobAsync(run, 1);
        Assert.NotEqual(first, again.JobId);
        Assert.Equal(first, again.RetryOf);
        Assert.Contains(first, again.Draft.DependsOn);
        Assert.Contains("\"Too \\\"dark\\\"\\nand cold.\"", again.Draft.Prompt);
        Assert.EndsWith("Step 1.", again.Draft.Prompt);
        Assert.NotEqual(between, (await node.JobAsync(run, 5)).JobId);
        Assert.Contains(again.JobId, (await node.JobAsync(run, 5)).Draft.DependsOn);
        Assert.Equal(beside, (await node.JobAsync(run, 4)).JobId); // not on the way to the pause

        // The rounds are used, so declining now stops the branch.
        Assert.True((await DecideAsync(node, run, new { round = 1, approve = false, reason = "Still dark." })).IsSuccessStatusCode);
        await node.UntilAsync(run, "Cancelled");
        Assert.Equal(["sent-back", "declined"], (await StepAsync(node, run, 2))["decisions"]!.AsArray().Select(d => d!["decision"]!.GetValue<string>()));
    }

    // AC5
    [Fact]
    public async Task Simultaneous_decisions_decide_once()
    {
        await using var node = await StartAsync();
        var run = await node.RunAsync(Card(1), Pause(2, new { approval = true }, 1), Card(3, 2));
        await PausedAsync(node, run);
        var replies = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => DecideAsync(node, run, new { round = 0, approve = i % 2 == 0, reason = "No" })));
        Assert.Equal(3, replies.Count(r => r.IsSuccessStatusCode));
        Assert.Equal(3, replies.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single((await StepAsync(node, run, 2))["decisions"]!.AsArray());
    }

    // AC6, AC7
    [Fact]
    public async Task Answers_survive_a_restart_and_nothing_else_decides()
    {
        var data = TestNode.NewDataDirectory();
        Guid run;
        await using (var node = await StartAsync(data))
        {
            run = await node.RunAsync(Card(1), Pause(2, Questions, 1), Card(3, 2));
            await PausedAsync(node, run);
            Assert.True((await node.Client.PutAsJsonAsync(Url(run) + "/draft", new { answers = new { message = "Hello" }, reason = "Maybe" })).IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await node.Node.CreateClient().PostAsJsonAsync(Url(run) + "/decide", new { round = 0, approve = true })).StatusCode);
        }
        await using var next = await StartAsync(data);
        var form = await PausedAsync(next, run);
        Assert.Equal("Hello", form["draft"]!["answers"]!["message"]!.GetValue<string>());
        Assert.Equal("Maybe", form["draft"]!["reason"]!.GetValue<string>());
        next.Time.Advance(TimeSpan.FromHours(30));
        await Task.Delay(100);
        Assert.Equal("Paused", (await StepAsync(next, run, 2))["status"]!.GetValue<string>());
    }

    // AC3, AC4 through a nested workflow
    [Fact]
    public async Task A_nested_workflow_gets_the_answers_and_runs_again_when_sent_back()
    {
        await using var node = await StartAsync();
        var nested = Card(3, 2);
        (nested["kind"], nested["prompt"], nested["title"]) = ("workflow", "", "Publish");
        nested["workflow"] = Definition(Pause(1, new { approval = true }), Card(2, 1));
        var run = await node.RunAsync(Card(1), Pause(2, new { questions = new[] { new { name = "price", text = "Price?", type = "text" } } }, 1), nested,
            Pause(4, new { approval = true, backTo = 1, rounds = 2 }, 3));
        await PausedAsync(node, run);
        Assert.True((await DecideAsync(node, run, new { round = 0, approve = true, answers = new { price = "250" } })).IsSuccessStatusCode);
        async Task<Guid> ChildAsync()
        {
            await node.UntilAsync(run, "Paused");
            return (await node.GetAsync($"/api/workflows/{run}"))["subRuns"]![0]!["runId"]!.GetValue<Guid>();
        }
        var child = await ChildAsync();
        await PausedAsync(node, child, 1);
        Assert.True((await DecideAsync(node, child, new { round = 0, approve = true }, 1)).IsSuccessStatusCode);
        await PausedAsync(node, run, 4);
        var published = await node.JobAsync(child, 2);
        Assert.Contains("\"price\":\"250\"", published.Draft.Prompt);
        Assert.Contains((await node.JobAsync(run, 1)).JobId, published.Draft.DependsOn);

        Assert.True((await DecideAsync(node, run, new { round = 0, approve = false, reason = "Again" }, 4)).IsSuccessStatusCode);
        await PausedAsync(node, run, 2, round: 1); // it asks again on the way
        Assert.True((await DecideAsync(node, run, new { round = 1, approve = true, answers = new { price = "300" } })).IsSuccessStatusCode);
        var second = await ChildAsync();
        Assert.NotEqual(child, second);
        await PausedAsync(node, second, 1);
    }

    // AC1: what a definition may hold
    [Theory]
    [InlineData("""{ "approval": false }""")]
    [InlineData("""{ "approval": true, "backTo": 3 }""")]
    [InlineData("""{ "approval": true, "backTo": 1, "rounds": 11 }""")]
    [InlineData("""{ "questions": [{ "name": "a", "text": "A?", "type": "choice" }] }""")]
    [InlineData("""{ "questions": [{ "name": "a b", "text": "A?", "type": "text" }] }""")]
    [InlineData("""{ "questions": [{ "name": "a", "text": "A?", "type": "text" }, { "name": "a", "text": "B?", "type": "text" }] }""")]
    [InlineData("""{ "questions": [{ "name": "a", "text": "A?", "type": "date" }] }""")]
    public async Task A_wrong_decision_is_refused_before_the_run(string decision)
    {
        await using var node = await StartAsync(accepting: false);
        var card = Pause(2, new { }, 1);
        card["decision"] = JsonNode.Parse(decision);
        var response = await node.Client.PostAsJsonAsync("/api/workflows", new { id = Guid.NewGuid(), definition = Definition(Card(1), card, Card(3, 2)) });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_workflow_file_keeps_the_decision()
    {
        await using var node = await StartAsync(accepting: false);
        var definition = Definition(Card(1), Pause(2, new { approval = true, backTo = 1, rounds = 2, questions = new[] { new { name = "who", text = "Who?", type = "choice", options = new[] { "a", "b" }, required = false } } }, 1));
        var file = await node.Client.PostAsJsonAsync("/api/workflows/download", definition);
        Assert.True(file.IsSuccessStatusCode, await file.Content.ReadAsStringAsync());
        var back = await node.Client.PostAsJsonAsync("/api/workflows/upload", await file.Content.ReadFromJsonAsync<JsonObject>());
        var decision = (await back.Content.ReadFromJsonAsync<JsonObject>())!["cards"]![1]!["decision"]!;
        Assert.Equal(1, decision["backTo"]!.GetValue<int>());
        Assert.Equal("b", decision["questions"]![0]!["options"]![1]!.GetValue<string>());
        Assert.False(decision["questions"]![0]!["required"]!.GetValue<bool>());
    }
}
