// Traces to: L2-312, L2-020, L2-021
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed class JobDraftModelTierTests
{
    // L2-312 AC1: all four tiers are accepted, stored, and returned on GET /api/jobs/{id}.
    [Theory]
    [InlineData("frontier")]
    [InlineData("deep-work")]
    [InlineData("balanced")]
    [InlineData("fast")]
    public async Task Valid_model_tier_is_accepted_and_stored_on_job_draft(string tier)
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = $"Run with {tier}",
            ["prompt"] = $"Do work on {tier}",
            ["modelTier"] = tier,
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var job = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.Equal(tier, job.GetProperty("draft").GetProperty("modelTier").GetString());
    }

    // L2-312 AC1: invalid modelTier values are rejected with 400 naming modelTier.
    [Theory]
    [InlineData("""{ "title": "T", "prompt": "P", "modelTier": "Frontier" }""")]
    [InlineData("""{ "title": "T", "prompt": "P", "modelTier": "turbo" }""")]
    [InlineData("""{ "title": "T", "prompt": "P", "modelTier": "" }""")]
    [InlineData("""{ "title": "T", "prompt": "P", "modelTier": 1 }""")]
    public async Task Invalid_model_tier_is_rejected(string body)
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsync("/api/jobs", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("modelTier", out _), $"expected modelTier error: {errors}");
    }

    // L2-312 AC1: omitted modelTier is omitted from serialized JSON for mixed-version peer compatibility.
    [Fact]
    public void Omitted_model_tier_is_omitted_from_serialized_draft_json()
    {
        var draft = new JobDraft { Title = "Plain", Prompt = "Do something" };
        var json = JsonSerializer.Serialize(draft, LedgerJson.Options);

        Assert.DoesNotContain("modelTier", json, StringComparison.OrdinalIgnoreCase);
        Assert.True(JobDraftParser.Validate(draft).IsValid);
    }

    // L2-312 AC1: different tiers with the same prompt do not deduplicate; same tier does deduplicate.
    [Fact]
    public async Task Model_tier_participates_in_deduplication_identity()
    {
        var withoutTier = new JobDraft { Title = "T", Prompt = "Same prompt" };
        var frontier = withoutTier with { ModelTier = "frontier" };
        var fast = withoutTier with { ModelTier = "fast" };

        Assert.NotEqual(DedupIdentity.Of(withoutTier), DedupIdentity.Of(frontier));
        Assert.NotEqual(DedupIdentity.Of(frontier), DedupIdentity.Of(fast));
        Assert.Equal(DedupIdentity.Of(frontier), DedupIdentity.Of(frontier with { Title = "Other title" }));

        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = false });

        var r1 = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["title"] = "A", ["prompt"] = "Same prompt", ["modelTier"] = "frontier" });
        var r2 = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["title"] = "B", ["prompt"] = "Same prompt", ["modelTier"] = "fast" });
        var r3 = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["title"] = "C", ["prompt"] = "Same prompt", ["modelTier"] = "frontier" });

        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        var j3 = await r3.Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(j1.GetProperty("deduplicated").GetBoolean());
        Assert.False(j2.GetProperty("deduplicated").GetBoolean());
        Assert.NotEqual(j1.GetProperty("jobId").GetGuid(), j2.GetProperty("jobId").GetGuid());
        Assert.True(j3.GetProperty("deduplicated").GetBoolean());
        Assert.Equal(j1.GetProperty("jobId").GetGuid(), j3.GetProperty("jobId").GetGuid());
    }

    // L2-312 AC1: retry and standalone job schedules preserve modelTier.
    [Fact]
    public async Task Retry_and_schedule_preserve_model_tier()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = false });

        var created = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Cancel and retry",
            ["prompt"] = "Check retry",
            ["modelTier"] = "deep-work",
        });
        var firstId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsync($"/api/jobs/{firstId}/cancel", null)).StatusCode);

        var retried = await client.PostAsync($"/api/jobs/{firstId}/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        var retryId = (await retried.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var retryJob = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{retryId}");
        Assert.Equal("deep-work", retryJob.GetProperty("draft").GetProperty("modelTier").GetString());

        var schedule = new ScheduleRequest(
            DateTimeOffset.UtcNow.AddHours(1).ToString("O"),
            Job: JsonSerializer.SerializeToElement(new { title = "Later", prompt = "Run later", modelTier = "balanced" }));
        Assert.Equal("balanced", schedule.Draft().ModelTier);
    }
}
