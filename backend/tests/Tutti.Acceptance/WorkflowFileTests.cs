// Traces to: L2-098. Real owner routes, isolated templates, runs and ledger.
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string Upload = Url + "/upload";
    private const string Download = Url + "/download";

    // L2-098 AC1, AC3. A graph can move between two factories without starting work.
    [Fact]
    public async Task Workflow_file_round_trips_a_template_and_an_edited_draft_without_writes()
    {
        await using var source = new TestNode().JoinFactory(Factory);
        var owner = await source.CreateSessionClientAsync();
        var body = Parameterized();
        var cards = body["definition"]!["cards"]!;
        cards[0]!["repository"] = new JsonObject { ["url"] = "https://example.org/app", ["ref"] = "next" };
        cards[0]!["pushBranch"] = true;
        cards[0]!["loop"] = Loop(1)["loop"]!.DeepClone();
        cards[1]!["generation"] = "review";
        cards[1]!["prompt"] = "Review 🎵 {{project}}\n{{job.format}} with {{job.project}}";
        var saved = await owner.PostAsJsonAsync(Templates, body);
        saved.EnsureSuccessStatusCode();
        var expected = (await saved.Content.ReadFromJsonAsync<JsonObject>())!;
        var url = $"{Templates}/{body["id"]!.GetValue<Guid>()}/download";
        var response = await owner.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("invoice-export.workflow.json", response.Content.Headers.ContentDisposition!.FileNameStar);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var file = JsonNode.Parse(bytes)!.AsObject();
        Assert.Equal(3, file.Count);
        Assert.Equal("tutti.workflow", file["format"]!.GetValue<string>());
        Assert.Equal(1, file["version"]!.GetValue<int>());
        Assert.True(JsonNode.DeepEquals(expected["definition"], file["definition"]));

        await using var destination = new TestNode().JoinFactory(new(Guid.NewGuid(), "Second", new byte[32]));
        var other = await destination.CreateSessionClientAsync();
        var opened = await other.PostAsync(Upload, new ByteArrayContent(bytes));
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var draft = (await opened.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.True(JsonNode.DeepEquals(file["definition"], draft));
        draft["title"] = "../Invoices\r\n2026";
        draft["cards"]![1]!["x"] = 904;
        var edited = await other.PostAsJsonAsync(Download, draft);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal("invoices-2026.workflow.json", edited.Content.Headers.ContentDisposition!.FileNameStar);
        Assert.True(JsonNode.DeepEquals(draft, (await edited.Content.ReadFromJsonAsync<JsonObject>())!["definition"]));
        Assert.True(JsonNode.DeepEquals(expected, await owner.GetFromJsonAsync<JsonObject>($"{Templates}/{body["id"]!.GetValue<Guid>()}")));
        OnlyBundledTemplate((await other.GetFromJsonAsync<JsonArray>(Templates))!);
        foreach (var client in new[] { owner, other })
        {
            Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Url))!);
            Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Loops))!);
            Assert.Empty((await client.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
        }
    }

    // L2-098 AC2. A repeat stores only its branch with the private run inputs already substituted.
    [Fact]
    public async Task Workflow_file_uses_the_original_source_for_runs_and_scheduled_repeats()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var body = Parameterized();
        body["definition"]!["cards"]![1]!["loop"] = Loop(2, "prompt")["loop"]!.DeepClone();
        (await owner.PostAsJsonAsync(Templates, body)).EnsureSuccessStatusCode();
        body["values"] = new JsonArray(Binding("project", "private-project"), Binding("format", "private-format", 2));
        var run = await Start(owner, body);
        foreach (var job in run["jobs"]!.AsArray()) Succeed(node, job!["jobId"]!.GetValue<Guid>());
        time.Advance(TimeSpan.FromSeconds(61));
        await TestNode.Eventually(() => runs.Recent().Count == 2, time);
        var repeat = runs.Get(runs.Recent().First().Id)!;
        Assert.Contains("private-format", Assert.Single(repeat.Definition.Cards).Prompt);
        foreach (var id in new[] { run["id"]!.GetValue<Guid>(), repeat.Id })
        {
            var response = await owner.GetAsync($"{Url}/{id}/download");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var text = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("private-", text);
            var file = JsonNode.Parse(text)!.AsObject();
            Assert.Equal(3, file.Count);
            Assert.True(JsonNode.DeepEquals(run["source"], file["definition"]));
        }
        var simple = await Start(owner, Request(Card(1)));
        var original = await owner.GetFromJsonAsync<JsonObject>($"{Url}/{simple["id"]!.GetValue<Guid>()}/download");
        Assert.True(JsonNode.DeepEquals(simple["definition"], original!["definition"]));
    }

    // L2-098 AC2, AC5. Check the same protections on every path, including a token with owner cookies.
    [Fact]
    public async Task Workflow_files_are_owner_only_and_require_membership_and_csrf()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();
        var stranger = node.CreateClient();
        var missing = Guid.NewGuid();
        string[] gets = [$"{Url}/{missing}/download", $"{Templates}/{missing}/download"];
        string[] posts = [Upload, Download];
        foreach (var route in gets) Assert.Equal(HttpStatusCode.Conflict, (await owner.GetAsync(route)).StatusCode);
        foreach (var route in posts) Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(route, null)).StatusCode);
        node.JoinFactory(Factory);
        foreach (var route in gets)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync(route)).StatusCode);
        }
        var noCsrf = await node.CreateSessionClientAsync();
        noCsrf.DefaultRequestHeaders.Remove("X-CSRF-Token");
        foreach (var route in posts) Assert.Equal(HttpStatusCode.Forbidden, (await noCsrf.PostAsync(route, null)).StatusCode);
        var token = await owner.PostAsJsonAsync("/api/client-tokens", new { name = "File test" });
        owner.DefaultRequestHeaders.Authorization = new("Bearer", (await token.Content.ReadFromJsonAsync<JsonObject>())!["token"]!.ToString());
        foreach (var route in gets) Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(route)).StatusCode);
        foreach (var route in posts) Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync(route, null)).StatusCode);
    }

    // L2-098 AC4. Check the raw JSON, including repeated keys a browser parser could lose.
    [Fact]
    public async Task Workflow_file_rejects_ambiguous_or_invalid_input_before_opening_the_editor()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var file = new JsonObject { ["format"] = "tutti.workflow", ["version"] = 1, ["definition"] = Parameterized()["definition"]!.DeepClone() };
        var json = file.ToJsonString();
        var invalid = new[]
        {
            "null", "{}", json[..^1], json.Replace("tutti.workflow", "different"),
            json.Replace("\"version\":1", "\"version\":2"),
            json.Replace("\"version\":1", "\"version\":2,\"version\":1"),
            json.Replace("\"version\":1", "\"Version\":1"),
            json.Replace("\"version\":1", "\"version\":\"1\""),
            json.Replace("\"title\":\"Job 1\"", "\"title\":\"Ignored\",\"title\":\"Job 1\""),
            json.Replace("\"x\":20,", ""), json.Replace("\"x\":20", "\"x\":\"20\""),
            json.Replace("\"x\":20", "\"x\":20,\"jobId\":42"),
            json.Replace("\"x\":20", "\"x\":20,\"repository\":{\"url\":\"file:///private\"}"),
            json.Replace("\"x\":20", "\"x\":20,\"loop\":{\"interval\":\"never\",\"scope\":\"prompt\",\"seconds\":1}"),
            json.Replace("\"after\":[]", "\"after\":[2]"), json.Replace("job.format", "job.absent"),
            json.Replace("\"x\":20", "\"x\":20,\"generation\":\"unsafe\""),
            json.Replace("\"format\":", "\"revision\":1,\"format\":"),
        };
        foreach (var text in invalid)
        {
            var response = await owner.PostAsync(Upload, new StringContent(text, Encoding.UTF8, "application/json"));
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected rejection of {text}, got {response.StatusCode}");
        }
        var invalidUtf8 = Encoding.UTF8.GetBytes(json);
        invalidUtf8[json.IndexOf("Job 1", StringComparison.Ordinal)] = 0xff;
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync(Upload, new ByteArrayContent(invalidUtf8))).StatusCode);
        var tooLarge = new StringContent(json.PadRight(1024 * 1024 + 1), Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await owner.PostAsync(Upload, tooLarge)).StatusCode);
        var bom = new ByteArrayContent([0xef, 0xbb, 0xbf, .. Encoding.UTF8.GetBytes(json)]);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync(Upload, bom)).StatusCode);
        OnlyBundledTemplate((await owner.GetFromJsonAsync<JsonArray>(Templates))!);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
    }

    // L2-098 AC1, AC4. Fall back to compact JSON near the limit and keep an optional Git ref optional.
    [Fact]
    public async Task Workflow_file_near_the_limit_can_be_read_back_and_saved()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var body = Request(Enumerable.Range(1, 16).Select(i =>
        {
            var card = Card(i);
            card["prompt"] = new string('A', 65_360);
            return card;
        }).ToArray());
        var draft = body["definition"]!;
        draft["title"] = "NUL";
        draft["cards"]![0]!["repository"] = new JsonObject { ["url"] = "git@example.org:team/app.git" };
        var response = await owner.PostAsJsonAsync(Download, draft);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("tutti.workflow.json", response.Content.Headers.ContentDisposition!.FileNameStar);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.InRange(bytes.Length, 1_045_000, 1024 * 1024);
        var opened = await owner.PostAsync(Upload, new ByteArrayContent(bytes));
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        body["definition"] = await opened.Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(Templates, body)).StatusCode);
    }

    [Fact]
    public async Task Family_day_requires_full_research_files_on_every_dependency()
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(DocsNode.RepoRoot(), "docs", "workflows", "family-day-planning.workflow.json"));
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var opened = await owner.PostAsync(Upload, new ByteArrayContent(bytes));
        var cards = (await opened.Content.ReadFromJsonAsync<JsonObject>())!["cards"]!.AsArray();
        foreach (var card in cards.Skip(1))
        {
            Assert.True(JsonNode.DeepEquals(card!["after"], card["filesFrom"]), card["title"]!.ToString());
            Assert.Contains("TUTTI_INPUT_DIR", card["prompt"]!.ToString());
        }
        Assert.Equal(8, cards[9]!["filesFrom"]!.AsArray().Count);
        Assert.DoesNotContain("Extract only", cards[9]!["prompt"]!.ToString());
    }

    // L2-098 AC6. Exercise the files that ship with the repository against the actual API.
    [Theory]
    [InlineData("family-day-planning", "Family Day Planning", 10, "PostalCode")]
    [InlineData("software-development", "Software Development", 12, "repoDisplayName")]
    [InlineData("parallel-epics", "Parallel Epics", 1, "IssueDirectory")]
    [InlineData("pause-for-review", "Pause for Review", 3, "Issue")]
    public async Task Workflow_file_example_round_trips_through_a_fresh_template(
        string stem, string title, int count, string requiredInput)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(DocsNode.RepoRoot(), "docs", "workflows", stem + ".workflow.json"));
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var opened = await owner.PostAsync(Upload, new ByteArrayContent(bytes));
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var draft = (await opened.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(title, draft["title"]!.ToString());
        Assert.Equal(count, draft["cards"]!.AsArray().Count);
        var input = draft["parameters"]!.AsArray().Single(p => p!["name"]!.ToString() == requiredInput);
        Assert.Null(input!["defaultValue"]);
        var id = Guid.NewGuid();
        var saved = await owner.PostAsJsonAsync(Templates, new { id, definition = draft });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var response = await owner.GetAsync($"{Templates}/{id}/download");
        Assert.Equal(stem + ".workflow.json", response.Content.Headers.ContentDisposition!.FileNameStar);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(bytes), await response.Content.ReadFromJsonAsync<JsonObject>()));
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
    }

    // L2-098 AC2. Source prompts contain placeholders, but titles may come from resolved text.
    [Fact]
    public async Task Workflow_file_excludes_launch_values_from_unsaved_run_titles_and_filenames()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var body = Parameterized();
        var first = body["definition"]!["cards"]![0]!;
        // A template with just the same name cannot vouch for these job labels.
        body["definition"]!["title"] = "Export private-project";
        (await owner.PostAsJsonAsync(Templates, body)).EnsureSuccessStatusCode();
        first["title"] = "Build private-project";
        body["definition"]!["cards"]![1]!["title"] = "Test private-format";
        body["values"] = new JsonArray(Binding("project", "private-project"), Binding("format", "private-format", 2));
        var run = await Start(owner, body);
        var url = $"{Url}/{run["id"]!.GetValue<Guid>()}";
        var response = await owner.GetAsync(url + "/download");
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.DoesNotContain("private-", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("private-", response.Content.Headers.ContentDisposition!.FileNameStar!);
        var uploaded = await owner.PostAsync(Upload, new ByteArrayContent(bytes));
        var draft = (await uploaded.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(first["prompt"]!.ToString(), draft["cards"]![0]!["prompt"]!.ToString());
        Assert.Equal(1, draft["cards"]![1]!["after"]![0]!.GetValue<int>());
        Assert.Equal("Export private-project", (await owner.GetFromJsonAsync<JsonObject>(url))!["definition"]!["title"]!.ToString());
    }
}
