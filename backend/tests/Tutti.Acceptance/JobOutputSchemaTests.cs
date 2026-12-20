// Traces to: L2-066, L2-065
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>
/// JSON output that matches a schema (slice 103): the schema is checked when the draft is posted, given to the
/// agent, and the output is checked against it before the job ends.
/// </summary>
public class JobOutputSchemaTests
{
    private static JsonObject TotalSchema() => new()
    {
        ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
        ["title"] = "invoice-count v1",
        ["type"] = "object",
        ["required"] = new JsonArray("total"),
        ["properties"] = new JsonObject { ["total"] = new JsonObject { ["type"] = "integer" } },
    };

    private static JsonObject SpecSchema() => new()
    {
        ["title"] = "spec v3",
        ["type"] = "object",
        ["required"] = new JsonArray("title", "acceptance_criteria"),
        ["properties"] = new JsonObject
        {
            ["title"] = new JsonObject { ["type"] = "string" },
            ["acceptance_criteria"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["$ref"] = "#/$defs/criterion" } },
            ["priority"] = new JsonObject { ["enum"] = new JsonArray("low", "normal", "high") },
        },
        ["$defs"] = new JsonObject { ["criterion"] = new JsonObject { ["type"] = "string" } },
    };

    private static JsonObject Draft(JsonNode? schema, string format = "json")
    {
        var draft = JobOutputTests.Draft(format);
        if (schema is not null) draft["output"]!["schema"] = schema;
        return draft;
    }

    private static async Task<HttpResponseMessage> Post(TestNode node, JsonObject draft) =>
        await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", draft);

    private static async Task<Guid> Submit(TestNode node, JsonObject draft)
    {
        var response = await Post(node, draft);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static async Task<JsonElement> Finished(TestNode node, Guid id)
    {
        await TestNode.Eventually(() => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!.Status.IsTerminal());
        return await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
    }

    private static async Task<(TestNode, FakeAgentRunner)> NodeWithAgent()
    {
        var node = new TestNode();
        await node.InstallFakeAgentAsync();
        return (node, node.Services.GetRequiredService<FakeAgentRunner>());
    }

    private static async Task<JsonElement> Problem(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    // L2-066 AC1: output that matches succeeds, with the output in the result.
    [Fact]
    public async Task Output_that_matches_the_schema_succeeds()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = JobOutputTests.Writes("{\"total\": 3}");

        var job = await Finished(node, await Submit(node, Draft(TotalSchema())));

        Assert.Equal("Succeeded", job.GetProperty("status").GetString());
        Assert.Equal(3, job.GetProperty("result").GetProperty("output").GetProperty("total").GetInt32());
        Assert.False(job.GetProperty("result").TryGetProperty("outputErrors", out var errors) && errors.ValueKind != JsonValueKind.Null);
        Assert.Equal("invoice-count v1", job.GetProperty("draft").GetProperty("output").GetProperty("schema").GetProperty("title").GetString());
    }

    // L2-066 AC2: output that doesn't match fails the job, never Succeeded, with the errors and the output kept.
    [Fact]
    public async Task Output_that_does_not_match_fails_the_job_with_its_errors()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = JobOutputTests.Writes("{\"total\": \"three\"}");

        var id = await Submit(node, Draft(TotalSchema()));
        var job = await Finished(node, id);

        Assert.Equal("Failed", job.GetProperty("status").GetString());
        var result = job.GetProperty("result");
        Assert.Equal("The output does not match the schema", result.GetProperty("summary").GetString());
        Assert.Equal("three", result.GetProperty("output").GetProperty("total").GetString());
        var error = Assert.Single(result.GetProperty("outputErrors").EnumerateArray());
        Assert.Equal("/total", error.GetProperty("path").GetString());
        Assert.Equal("total is a string; the schema wants an integer.", error.GetProperty("message").GetString());
        var events = node.Services.GetRequiredService<LedgerStore>().EventsFor(id);
        Assert.Equal(JobOutcome.Failed, Assert.Single(events.OfType<JobCompleted>()).Outcome);

        var list = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/jobs");
        var row = list.GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetGuid() == id);
        Assert.True(row.GetProperty("outputMismatched").GetBoolean());
    }

    // L2-066: each error is a plain sentence that names the field, as the Job Detail design shows.
    [Fact]
    public async Task Errors_are_plain_sentences_that_name_the_field()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = JobOutputTests.Writes("{\"title\": \"Team invitations\", \"priority\": \"urgent\"}");

        var job = await Finished(node, await Submit(node, Draft(SpecSchema())));

        var messages = job.GetProperty("result").GetProperty("outputErrors").EnumerateArray()
            .Select(e => (e.GetProperty("path").GetString(), e.GetProperty("message").GetString())).ToList();
        Assert.Contains(("", "acceptance_criteria is missing; the schema requires it."), messages);
        Assert.Contains(("/priority", "priority is \"urgent\"; the schema allows low, normal or high."), messages);
        Assert.Equal(2, messages.Count);
    }

    // L2-066: at most 20 errors are kept.
    [Fact]
    public async Task At_most_twenty_errors_are_kept()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        var schema = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer" } };
        runner.Script = JobOutputTests.Writes(JsonSerializer.Serialize(Enumerable.Range(0, 30).Select(i => $"n{i}")));

        var job = await Finished(node, await Submit(node, Draft(schema)));

        Assert.Equal(20, job.GetProperty("result").GetProperty("outputErrors").GetArrayLength());
        Assert.Equal("/0", job.GetProperty("result").GetProperty("outputErrors")[0].GetProperty("path").GetString());
    }

    // L2-066 AC3: a schema that isn't a valid JSON Schema is refused.
    [Fact]
    public async Task An_invalid_schema_is_refused()
    {
        await using var node = new TestNode();

        var problem = await Problem(await Post(node, Draft(new JsonObject { ["type"] = 5 })));

        Assert.Equal("output-schema-invalid", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty("output.schema", out _));
    }

    // L2-066 AC3: a $ref outside the schema is refused before anything could fetch it.
    [Theory]
    [InlineData("https://example.com/s.json")]
    [InlineData("other.json#/defs/a")]
    [InlineData("urn:example:schema")]
    public async Task A_reference_outside_the_schema_is_refused(string reference)
    {
        await using var node = new TestNode();
        var schema = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject { ["a"] = new JsonObject { ["$ref"] = reference } } };

        var problem = await Problem(await Post(node, Draft(schema)));

        Assert.Equal("output-schema-external-ref", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty("output.schema", out _));
    }

    // L2-066: a $ref inside the schema is fine.
    [Fact]
    public async Task A_reference_inside_the_schema_is_accepted()
    {
        await using var node = new TestNode();

        var response = await Post(node, Draft(SpecSchema()));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    // L2-066 AC4: larger than 64 KiB, with text output, or not an object: keyed output.schema.
    [Fact]
    public async Task A_schema_larger_than_64_KiB_is_refused()
    {
        await using var node = new TestNode();
        var schema = TotalSchema();
        schema["description"] = new string('x', 64 * 1024);

        var problem = await Problem(await Post(node, Draft(schema)));

        Assert.True(problem.GetProperty("errors").TryGetProperty("output.schema", out _));
    }

    [Fact]
    public async Task A_schema_with_text_output_is_refused()
    {
        await using var node = new TestNode();

        var problem = await Problem(await Post(node, Draft(TotalSchema(), format: "text")));

        Assert.True(problem.GetProperty("errors").TryGetProperty("output.schema", out _));
    }

    [Fact]
    public async Task A_schema_that_is_not_an_object_is_refused()
    {
        await using var node = new TestNode();

        var problem = await Problem(await Post(node, Draft(JsonValue.Create("an integer total"))));

        Assert.True(problem.GetProperty("errors").TryGetProperty("output.schema", out _));
    }

    // L2-066 AC5: the agent is given the schema.
    [Fact]
    public async Task The_preamble_contains_the_schema()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = JobOutputTests.Writes("{\"total\": 3}");

        await Finished(node, await Submit(node, Draft(TotalSchema())));

        var run = Assert.Single(runner.Runs);
        var prompt = run.Arguments[run.Arguments.ToList().IndexOf("-p") + 1];
        Assert.Contains("JSON Schema", prompt);
        Assert.Contains("\"invoice-count v1\"", prompt);
        Assert.Contains("\"required\"", prompt);
    }
}
