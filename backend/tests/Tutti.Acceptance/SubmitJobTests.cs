// Traces to: L2-020, L2-018
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public class SubmitJobTests(TestNode node) : IClassFixture<TestNode>
{
    public static JsonObject ValidDraft() => new()
    {
        ["kind"] = "implement",
        ["title"] = "Add login page",
        ["prompt"] = $"Add a login page {Guid.NewGuid()}",
        ["repository"] = new JsonObject { ["url"] = "https://github.com/example/app.git", ["ref"] = "main" },
        ["requiredCapabilities"] = new JsonArray("os:linux", "tool:git"),
        ["priority"] = "high",
    };

    private static async Task<JsonElement> Problem(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static string[] ErrorFields(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToArray();

    private int EventCount() => node.Services.GetRequiredService<LedgerStore>().CountEvents();

    // L2-020 AC1 (local part): 202 within 200 ms with jobId, status Queued, deduplicated false and a Location header.
    [Fact]
    public async Task Valid_draft_is_accepted()
    {
        var client = await node.CreateSessionClientAsync();
        await client.PostAsJsonAsync("/api/jobs", ValidDraft()); // warm up

        var watch = Stopwatch.StartNew();
        var response = await client.PostAsJsonAsync("/api/jobs", ValidDraft());
        watch.Stop();

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.True(watch.ElapsedMilliseconds < 200, $"took {watch.ElapsedMilliseconds} ms");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var jobId = body.GetProperty("jobId").GetGuid();
        Assert.Equal("Queued", body.GetProperty("status").GetString());
        Assert.False(body.GetProperty("deduplicated").GetBoolean());
        Assert.Equal($"/api/jobs/{jobId}", response.Headers.Location?.OriginalString);

        var job = node.Services.GetRequiredService<LedgerStore>().GetJob(jobId)!;
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal("Add login page", job.Draft.Title);
        Assert.Equal(3, job.Draft.MaxAttempts);
    }

    // L2-020 AC2: every invalid field is listed and no event is written.
    [Fact]
    public async Task Invalid_fields_are_listed()
    {
        var client = await node.CreateSessionClientAsync();
        var draft = ValidDraft();
        draft.Remove("prompt");
        draft["colour"] = "blue";
        draft["requiredCapabilities"] = new JsonArray("Bad Tag!");
        var before = EventCount();

        var response = await client.PostAsJsonAsync("/api/jobs", draft);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var fields = ErrorFields(await Problem(response));
        Assert.Contains("prompt", fields);
        Assert.Contains("colour", fields);
        Assert.Contains("requiredCapabilities[0]", fields);
        Assert.Equal(before, EventCount());
    }

    [Theory]
    [InlineData("prompt", 65_537)]
    [InlineData("title", 201)]
    [InlineData("title", 0)]
    public async Task Field_lengths_are_enforced(string field, int length)
    {
        var client = await node.CreateSessionClientAsync();
        var draft = ValidDraft();
        draft[field] = new string('x', length);

        var response = await client.PostAsJsonAsync("/api/jobs", draft);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(field, ErrorFields(await Problem(response)));
    }

    [Theory]
    [InlineData("maxAttempts", 6)]
    [InlineData("maxAttempts", 0)]
    [InlineData("kind", "build")]
    [InlineData("priority", "urgent")]
    public async Task Field_values_are_enforced(string field, object value)
    {
        var client = await node.CreateSessionClientAsync();
        var draft = ValidDraft();
        draft[field] = JsonValue.Create(value);

        var response = await client.PostAsJsonAsync("/api/jobs", draft);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(field, ErrorFields(await Problem(response)));
    }

    // L2-020 AC3: a body over 128 KiB is refused with 413.
    [Fact]
    public async Task Oversized_body_is_refused()
    {
        var client = await node.CreateSessionClientAsync();
        var draft = ValidDraft();
        draft["prompt"] = new string('x', 130 * 1024);

        var response = await client.PostAsync("/api/jobs", new StringContent(draft.ToJsonString(), Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    // L2-020 AC4: file:// and http:// repositories are refused with error code repository-url-scheme.
    [Theory]
    [InlineData("file:///home/me/repo")]
    [InlineData("http://github.com/example/app.git")]
    public async Task Insecure_repository_schemes_are_refused(string url)
    {
        var client = await node.CreateSessionClientAsync();
        var draft = ValidDraft();
        draft["repository"] = new JsonObject { ["url"] = url };

        var response = await client.PostAsJsonAsync("/api/jobs", draft);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await Problem(response);
        Assert.Equal("repository-url-scheme", problem.GetProperty("code").GetString());
        Assert.Contains("repository.url", ErrorFields(problem));
    }

    [Theory]
    [InlineData("ssh://git@github.com/example/app.git")]
    [InlineData("git@github.com:example/app.git")]
    public async Task Ssh_repositories_are_accepted(string url)
    {
        var client = await node.CreateSessionClientAsync();
        var draft = ValidDraft();
        draft["repository"] = new JsonObject { ["url"] = url };

        var response = await client.PostAsJsonAsync("/api/jobs", draft);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    // L2-018 AC1: once 202 is returned the job is durable, so it survives the node stopping straight away.
    [Fact]
    public async Task Accepted_job_survives_a_restart()
    {
        var data = TestNode.NewDataDirectory();
        Guid jobId;
        await using (var first = TestNode.WithData(data))
        {
            var client = await first.CreateSessionClientAsync();
            var response = await client.PostAsJsonAsync("/api/jobs", ValidDraft());
            jobId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        }

        await using var second = TestNode.WithData(data);
        _ = second.Server;
        Assert.Equal(JobStatus.Queued, second.Services.GetRequiredService<LedgerStore>().GetJob(jobId)?.Status);
    }
}
