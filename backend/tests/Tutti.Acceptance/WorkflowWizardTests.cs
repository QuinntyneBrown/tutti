// Traces to: L2-259 AC1, AC5 and L2-098. Owner routes with a real template and ledger.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    [Theory]
    [InlineData("software-development", "repoDisplayName")]
    [InlineData("family-day-planning", "PostalCode")]
    [InlineData("parallel-epics", "IssueDirectory")]
    [InlineData("pause-for-review", "Issue")]
    public void Example_wizards_ask_for_the_required_input_first_and_explain_each_default(string file, string first)
    {
        var path = Path.Combine(DocsNode.RepoRoot(), "docs", "workflows", file + ".workflow.json");
        var definition = JsonNode.Parse(File.ReadAllText(path))!["definition"]!;
        var inputs = definition["parameters"]!.AsArray()
            .Concat(definition["cards"]!.AsArray().SelectMany(c => c!["parameters"]?.AsArray() ?? []))
            .OrderBy(p => p!["wizard"]?["order"]?.GetValue<int>()).ToArray();
        Assert.Equal(first, inputs[0]!["name"]!.GetValue<string>());
        for (var i = 0; i < inputs.Length; i++)
        {
            var wizard = inputs[i]!["wizard"];
            Assert.NotNull(wizard);
            Assert.Equal(i + 1, wizard["order"]!.GetValue<int>());
            Assert.EndsWith("?", wizard["question"]!.GetValue<string>());
            Assert.False(string.IsNullOrWhiteSpace(wizard["hint"]?.GetValue<string>()));
        }
    }

    [Fact]
    public async Task Wizard_guidance_survives_edits_and_file_exchange_but_never_enters_a_job()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var body = Parameterized();
        var definition = body["definition"]!;
        var wizard = new JsonObject
        {
            ["order"] = 2, ["question"] = "What are you building?", ["hint"] = "Choose a name.",
            ["tooltip"] = "Keep {{job.format}} literal.", ["example"] = "Résumé editor",
        };
        var local = new JsonObject { ["order"] = 1, ["question"] = "How should the tests read the data?" };
        definition["parameters"]![0]!["wizard"] = wizard;
        definition["cards"]![1]!["parameters"]![0]!["wizard"] = local;
        var response = await owner.PostAsJsonAsync(Templates, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        var uri = $"{Templates}/{saved["id"]}";
        wizard["hint"] = "Enter a recognizable name.";
        saved["definition"]!["parameters"]![0]!["wizard"] = wizard.DeepClone();
        (await owner.PostAsJsonAsync(Templates, saved)).EnsureSuccessStatusCode();
        var reopened = (await owner.GetFromJsonAsync<JsonObject>(uri))!["definition"]!;
        Assert.True(JsonNode.DeepEquals(wizard, reopened["parameters"]![0]!["wizard"]));
        var file = await owner.GetFromJsonAsync<JsonObject>(uri + "/download");
        var loaded = await owner.PostAsJsonAsync(Upload, file);
        loaded.EnsureSuccessStatusCode();
        Assert.True(JsonNode.DeepEquals(reopened, await loaded.Content.ReadFromJsonAsync<JsonObject>()));
        Assert.True(JsonNode.DeepEquals(local, reopened["cards"]![1]!["parameters"]![0]!["wizard"]));
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);

        body["values"] = new JsonArray(Binding("project", "My run"), Binding("format", "CSV", 2));
        var run = await Start(owner, body);
        Assert.True(JsonNode.DeepEquals(wizard, run["source"]!["parameters"]![0]!["wizard"]));
        Assert.DoesNotContain("wizard", run["definition"]!.ToJsonString());
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal("Test My run as CSV with fixtures", ledger.GetJob(JobId(run, 2))!.Draft.Prompt);
        var copy = await owner.GetStringAsync($"{Url}/{run["id"]}/download");
        Assert.DoesNotContain("My run", copy);
        Assert.True(JsonNode.DeepEquals(wizard, JsonNode.Parse(copy)!["definition"]!["parameters"]![0]!["wizard"]));
    }

    [Fact]
    public async Task Wizard_settings_have_the_same_limits_on_templates_files_runs_and_schedules()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var startAt = clock.GetUtcNow().AddMinutes(1);
        var body = Parameterized();
        var field = body["definition"]!["cards"]![1]!["parameters"]![0]!;
        field["defaultValue"] = "CSV";
        var settings = new JsonObject
        {
            ["order"] = 1, ["question"] = new string('q', 200), ["hint"] = new string('h', 500),
            ["tooltip"] = new string('t', 500), ["example"] = new string('e', 1000),
        };
        field["wizard"] = settings;
        var file = await owner.PostAsJsonAsync(Download, body["definition"]);
        file.EnsureSuccessStatusCode();
        var portable = (await file.Content.ReadFromJsonAsync<JsonObject>())!;
        (await owner.PostAsJsonAsync(Upload, portable)).EnsureSuccessStatusCode();
        foreach (var key in new[] { "order", "question", "hint", "tooltip", "example", "unknown" })
        {
            var invalid = settings.DeepClone();
            invalid[key] = key == "order" ? JsonValue.Create(0) : JsonValue.Create(settings[key] + "!");
            field["wizard"] = invalid;
            portable["definition"] = body["definition"]!.DeepClone();
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Upload, portable)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, body)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Download, body["definition"])).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, body)).StatusCode);
            var schedule = new { startAt, definition = body["definition"] };
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Schedules, schedule)).StatusCode);
        }
        OnlyBundledTemplate((await owner.GetFromJsonAsync<JsonArray>(Templates))!);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Schedules))!);

        field["wizard"] = settings;
        await Schedule(owner, new { startAt, definition = body["definition"], values = new[] { Binding("format", "PDF", 2) } });
        clock.Advance(TimeSpan.FromMinutes(1));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        var run = store.Get(Assert.Single(store.Recent()).Id)!;
        Assert.Equal("Test Invoices as PDF with fixtures", run.Definition.Cards[1].Prompt);
        Assert.Null(run.Definition.Cards[1].Parameters);
        Assert.Equal(1000, run.Source!.Cards[1].Parameters![0].Wizard!.Example!.Length);
    }
}
