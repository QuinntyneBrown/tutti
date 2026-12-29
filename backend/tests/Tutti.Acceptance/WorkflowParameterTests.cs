// Traces to: L2-094. Owner requests, persisted templates and actual job drafts.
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
    private static JsonObject Parameter(string name, string? initial = null)
    {
        var field = new JsonObject { ["name"] = name };
        if (initial is not null) field["defaultValue"] = initial;
        return field;
    }

    private static JsonObject Binding(string name, string value, int? cardId = null)
    {
        var binding = new JsonObject { ["name"] = name, ["value"] = value };
        if (cardId.HasValue) binding["cardId"] = cardId.Value;
        return binding;
    }

    private static JsonObject Parameterized()
    {
        var first = Card(1);
        first["prompt"] = "Build {{project}} using {{job.format}} for {{project}}";
        first["parameters"] = new JsonArray(Parameter("format", "HTML"));
        var second = Card(2, 1);
        second["prompt"] = "Test {{project}} as {{job.format}} with {{job.project}}";
        second["parameters"] = new JsonArray(Parameter("format"), Parameter("project", "fixtures"));
        var body = Request(first, second);
        body["definition"]!["parameters"] = new JsonArray(Parameter("project", "Invoices"));
        return body;
    }

    [Fact]
    public async Task Parameters_templates_preserve_each_scope_defaults_and_placeholders_across_restarts()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-parameters-");
        try
        {
            var body = Parameterized();
            var uri = $"{Templates}/{body["id"]!.GetValue<Guid>()}";
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var result = await owner.PostAsJsonAsync(Templates, body);
                Assert.Equal(HttpStatusCode.OK, result.StatusCode);
                Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
                Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
            }

            await using var reopened = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await reopened.CreateSessionClientAsync();
            var saved = (await client.GetFromJsonAsync<JsonObject>(uri))!;
            var definition = saved["definition"]!;
            Assert.True(JsonNode.DeepEquals(body["definition"]!["parameters"], definition["parameters"]));
            for (var i = 0; i < 2; i++)
            {
                var expected = body["definition"]!["cards"]![i]!;
                var actual = definition["cards"]![i]!;
                Assert.True(JsonNode.DeepEquals(expected["parameters"], actual["parameters"]));
                Assert.Equal(expected["prompt"]!.ToString(), actual["prompt"]!.ToString());
            }
            definition["parameters"]![0]!["defaultValue"] = "Sales";
            var updated = await client.PostAsJsonAsync(Templates, saved);
            Assert.Equal(2, (await updated.Content.ReadFromJsonAsync<JsonObject>())!["revision"]!.GetValue<int>());
            saved["values"] = new JsonArray(Binding("project", "Private"));
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, saved)).StatusCode);
            Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Url))!);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Parameters_reject_duplicate_or_invalid_definitions_and_unknown_references_before_save()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        foreach (var name in new[] { "", " ", "2project", "a b", "project", "job.key", "key\n", new string('x', 65) })
        {
            var body = Parameterized();
            body["definition"]!["parameters"]!.AsArray().Add(Parameter(name));
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, body)).StatusCode);
        }
        var invalid = Parameterized();
        invalid["definition"]!["cards"]![0]!["parameters"]!.AsArray().Add(null);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, invalid)).StatusCode);
        var wrong = Parameterized();
        wrong["definition"]!["cards"]![0]!["prompt"] = "Use {{job.project}}";
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, wrong)).StatusCode);
        OnlyBundledTemplate((await owner.GetFromJsonAsync<JsonArray>(Templates))!);
        var valid = Parameterized();
        valid["definition"]!["parameters"]!.AsArray().Add(Parameter("_product-1"));
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(Templates, valid)).StatusCode);
    }

    [Fact]
    public async Task Parameters_bind_once_per_scope_without_changing_the_source_template_or_reusing_values()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var jobs = node.Services.GetRequiredService<LedgerStore>();
        var body = Parameterized();
        var saved = await owner.PostAsJsonAsync(Templates, body);
        var template = (await saved.Content.ReadFromJsonAsync<JsonObject>())!;
        var path = $"{Templates}/{template["id"]}";
        body["values"] = new JsonArray(Binding("format", "PDF", 2), Binding("project", "Sales $1 {{job.format}} ✓"));
        var run = await Start(owner, body);
        var first = JobId(run, 1);
        var second = JobId(run, 2);
        var firstDraft = jobs.GetJob(first)!.Draft;
        var secondDraft = jobs.GetJob(second)!.Draft;
        Assert.Equal("Build Sales $1 {{job.format}} ✓ using HTML for Sales $1 {{job.format}} ✓", firstDraft.Prompt);
        Assert.Equal("Test Sales $1 {{job.format}} ✓ as PDF with fixtures", secondDraft.Prompt);
        Assert.Equal([first], secondDraft.DependsOn);
        Assert.Equal(firstDraft.Prompt, run["definition"]!["cards"]![0]!["prompt"]!.ToString());
        Assert.Null(run["definition"]!["parameters"]);
        Assert.Null(run["definition"]!["cards"]![0]!["parameters"]);
        Assert.True(JsonNode.DeepEquals(template["definition"], run["source"]));
        Assert.True(JsonNode.DeepEquals(template, await owner.GetFromJsonAsync<JsonObject>(path)));
        Assert.Equal(first, JobId(await Start(owner, body), 1));
        body["values"] = new JsonArray(Binding("format", "CSV", 2));
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Url, body)).StatusCode);
        body["id"] = Guid.NewGuid();
        var other = await Start(owner, body);
        Assert.Equal("Build Invoices using HTML for Invoices", jobs.GetJob(JobId(other, 1))!.Draft.Prompt);
        Assert.Equal("Test Invoices as CSV with fixtures", jobs.GetJob(JobId(other, 2))!.Draft.Prompt);
        Assert.Equal(firstDraft.Prompt, jobs.GetJob(first)!.Draft.Prompt);
        Assert.Equal(4, (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray().Count);
    }

    [Fact]
    public async Task Parameters_reject_bad_bindings_and_expansion_before_any_job_or_loop_is_created()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        foreach (var values in new JsonArray?[]
        {
            null, new(), new((JsonNode?)null), new(Binding("format", "  ", 2)),
            new(Binding("format", "CSV", 1)), new(Binding("format", "CSV", 3)),
            new(Binding("format", "CSV", 2), Binding("format", "PDF", 2)),
            new(Binding("format", "CSV", 2), Binding("other", "unknown")),
            new(Binding("format", "CSV", 2), Binding("Project", "case")),
            new(Binding("format", "CSV", 2), Binding("project", new string('x', 33_000))),
        })
        {
            var body = Parameterized();
            body["definition"]!["cards"]![0]!["loop"] = Loop(1)["loop"]!.DeepClone();
            body["values"] = values;
            var result = await owner.PostAsJsonAsync(Url, body);
            Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        }
        var missing = Parameterized();
        missing["definition"]!["cards"]![0]!["prompt"] = "{{unknown}}";
        missing["values"] = new JsonArray(Binding("format", "PDF", 2));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, missing)).StatusCode);
        var extra = Request(Card(1));
        extra["values"] = new JsonArray(Binding("unused", "text"));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, extra)).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Loops))!);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
        Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
    }

    [Fact]
    public async Task Parameters_allow_empty_scopes_and_preserve_braces_in_ordinary_prompts()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var card = Card(1);
        const string literal = "Show how to write {{ a }} in a template for {{job.name}}";
        card["prompt"] = literal;
        card["parameters"] = new JsonArray();
        var request = Request(card);
        request["definition"]!["parameters"] = new JsonArray();
        var run = await Start(owner, request);
        Assert.Null(run["source"]);
        var jobs = node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal(literal, jobs.GetJob(JobId(run, 1))!.Draft.Prompt);
        var local = Card(1);
        local["prompt"] = "Review {{ job.area }} in {{job.area}}";
        local["parameters"] = new JsonArray(Parameter("area", "ledger"));
        var byDefault = await Start(owner, Request(local));
        Assert.Equal("Review ledger in ledger", jobs.GetJob(JobId(byDefault, 1))!.Draft.Prompt);
    }

    [Fact]
    public async Task Parameters_loop_reuses_the_original_values_after_restart_and_template_deletion()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-parameter-loops-");
        try
        {
            var loop = Generator("auto", loop: true);
            loop["prompt"] = "Plan {{project}} tasks for {{job.area}}";
            loop["parameters"] = new JsonArray(Parameter("area", "backend"));
            var body = Request(loop);
            body["definition"]!["parameters"] = new JsonArray(Parameter("project"));
            var id = body["id"]!.GetValue<Guid>();
            Guid parent;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                (await owner.PostAsJsonAsync(Templates, body)).EnsureSuccessStatusCode();
                body["values"] = new JsonArray(Binding("project", "Invoices"), Binding("area", "{{project}}", 1));
                var run = await Start(owner, body);
                parent = JobId(run, 1);
                Succeed(node, parent, Tasks(0));
                node.Services.GetRequiredService<WorkflowService>().Tick();
                (await owner.DeleteAsync($"{Templates}/{id}?revision=1")).EnsureSuccessStatusCode();
            }
            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await restarted.CreateSessionClientAsync();
            var previous = await Start(client, body);
            Assert.Equal(parent, JobId(previous, 1));
            Assert.Equal("backend", previous["source"]!["cards"]![0]!["parameters"]![0]!["defaultValue"]!.ToString());
            var time = restarted.Services.GetRequiredService<FakeTimeProvider>();
            time.Advance(TimeSpan.FromMinutes(2));
            var store = restarted.Services.GetRequiredService<WorkflowStore>();
            await TestNode.Eventually(() => store.Recent().Count == 2, time);
            var repeat = store.Get(store.Recent().Single(r => r.Id != id).Id)!;
            var job = restarted.Services.GetRequiredService<LedgerStore>().GetJob(repeat.Jobs[0].JobId)!;
            Assert.Equal("Plan Invoices tasks for {{project}}", job.Draft.Prompt);
            Assert.NotNull(job.Draft.Output);
            Assert.Equal(job.Draft.Prompt, repeat.Definition.Cards[0].Prompt);
            OnlyBundledTemplate((await client.GetFromJsonAsync<JsonArray>(Templates))!);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Parameters_enforce_the_prompt_limit_and_compare_the_source_on_replay()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var card = Card(1);
        const string prompt = "{{title}}{{ title }}";
        card["prompt"] = prompt;
        var body = Request(card);
        var definition = body["definition"]!;
        var input = Parameter("title", new string('a', 65_537));
        definition["parameters"] = new JsonArray(input);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, body)).StatusCode);

        input["defaultValue"] = new string('a', 32_768);
        foreach (var oversized in new[] { "x" + prompt, prompt + "x" })
        {
            card["prompt"] = oversized;
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, body)).StatusCode);
        }
        card["prompt"] = prompt;
        var run = await Start(owner, body);
        var job = node.Services.GetRequiredService<LedgerStore>().GetJob(JobId(run, 1))!;
        Assert.Equal(new string('a', 65_536), job.Draft.Prompt);
        Assert.Equal("Job 1", job.Draft.Title);
        // The same resolved text with a different reusable prompt must not overwrite the source.
        card["prompt"] = "{{title}}{{title}}";
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Url, body)).StatusCode);
        Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Url))!);
    }

    // L2-094 AC7. Check the public inputs and the ledger without running an agent.
    [Fact]
    public async Task Parameters_check_integer_limits_before_dispatch_and_keep_text_unrestricted()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var card = Card(1);
        card["prompt"] = "{{MaxRounds}} {{job.Repetitions}} {{note}}";
        var repetitions = Parameter("Repetitions", "1");
        repetitions["integerRange"] = new JsonObject { ["minimum"] = 1 };
        card["parameters"] = new JsonArray(repetitions);
        var body = Request(card);
        var rounds = Parameter("MaxRounds", "10");
        rounds["integerRange"] = new JsonObject { ["minimum"] = 0, ["maximum"] = 10 };
        body["definition"]!["parameters"] = new JsonArray(rounds, Parameter("note", "free text"));
        foreach (var value in new[] { "100", "-1", "1.5", "1e1", "99999999999999999999", "bad-input" })
        {
            body["values"] = new JsonArray(Binding("MaxRounds", value));
            var response = await owner.PostAsJsonAsync(Url, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var detail = (await response.Content.ReadFromJsonAsync<JsonObject>())!["title"]!.ToString();
            Assert.Contains("MaxRounds", detail);
            Assert.Contains("0", detail);
            Assert.Contains("10", detail);
            Assert.DoesNotContain("bad-input", detail);
        }
        body["values"] = new JsonArray(Binding("Repetitions", "0", 1));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, body)).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<JsonArray>(Url))!);
        Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
        body.Remove("values");
        rounds["defaultValue"] = "11";
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, body)).StatusCode);
        rounds.Remove("defaultValue");
        rounds["integerRange"]!["minimum"] = 12;
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Templates, body)).StatusCode);
        rounds["integerRange"]!["minimum"] = 0;
        rounds["defaultValue"] = "10";
        var saved = await owner.PostAsJsonAsync(Templates, body);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(JsonNode.DeepEquals(rounds, (await saved.Content.ReadFromJsonAsync<JsonObject>())!["definition"]!["parameters"]![0]));
        foreach (var value in new[] { "0", "10" })
        {
            body["values"] = new JsonArray(Binding("MaxRounds", value));
            var run = await Start(owner, body);
            Assert.Equal(value + " 1 free text", run["definition"]!["cards"]![0]!["prompt"]!.ToString());
            body["id"] = Guid.NewGuid();
        }
    }
}
