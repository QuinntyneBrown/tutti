// Traces to: L2-038
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

/// <summary>
/// The job detail drawer (slice 026) reads GET /api/jobs/{id} and GET /api/jobs/{id}/events.
/// This end-to-end check pins the fields and spellings the Angular <c>JobDetail</c> relies on.
/// </summary>
public class JobDetailContractTests(TestNode node) : IClassFixture<TestNode>
{
    [Fact]
    public async Task Job_and_history_carry_what_the_drawer_shows()
    {
        var client = await node.CreateSessionClientAsync();
        var posted = await client.PostAsJsonAsync("/api/jobs", SubmitJobTests.ValidDraft());
        var jobId = (await posted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetString();

        var job = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{jobId}");
        Assert.Equal(jobId, job.GetProperty("jobId").GetString());
        Assert.Equal("Queued", job.GetProperty("status").GetString());
        var draft = job.GetProperty("draft");
        Assert.Equal("implement", draft.GetProperty("kind").GetString());
        Assert.Equal("high", draft.GetProperty("priority").GetString());
        Assert.Equal("Add login page", draft.GetProperty("title").GetString());
        Assert.False(string.IsNullOrEmpty(draft.GetProperty("prompt").GetString()));
        Assert.Equal(JsonValueKind.Array, draft.GetProperty("dependsOn").ValueKind);
        Assert.Equal(JsonValueKind.Array, draft.GetProperty("requiredCapabilities").ValueKind);
        Assert.Equal(3, draft.GetProperty("maxAttempts").GetInt32());
        Assert.True(job.GetProperty("createdBy").TryGetGuid(out _));
        Assert.Equal(0, job.GetProperty("attemptCount").GetInt32());
        Assert.True(job.GetProperty("createdAt").TryGetDateTimeOffset(out _));

        var events = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{jobId}/events");
        var created = events.EnumerateArray().First();
        Assert.Equal("JobCreated", created.GetProperty("type").GetString());
        Assert.True(created.GetProperty("origin").TryGetGuid(out _));
        Assert.True(created.GetProperty("at").TryGetDateTimeOffset(out _));
    }

    // L2-038 AC4: an unknown job is a 404 the drawer shows as "Job not found".
    [Fact]
    public async Task Unknown_job_is_not_found()
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.GetAsync($"/api/jobs/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Job not found", problem.GetProperty("title").GetString());
    }
}
