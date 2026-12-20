// Traces to: L2-036
using System.Net.Http.Json;
using System.Text.Json;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

/// <summary>
/// The job list (slice 023) reads GET /api/jobs and GET /api/node. This end-to-end check pins
/// the fields and spellings the Angular <c>JobSummary</c> and <c>JobRow</c> rely on.
/// </summary>
public class JobBoardContractTests(TestNode node) : IClassFixture<TestNode>
{
    // The API leaves null fields out (WhenWritingNull); the client treats a missing field as null.
    private static bool IsNull(JsonElement e, string name) =>
        !e.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null;

    [Fact]
    public async Task Jobs_list_carries_what_the_board_shows()
    {
        var client = await node.CreateSessionClientAsync();
        var posted = await client.PostAsJsonAsync("/api/jobs", SubmitJobTests.ValidDraft());
        var jobId = (await posted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetString();

        var page = await client.GetFromJsonAsync<JsonElement>("/api/jobs?limit=200");
        Assert.True(page.GetProperty("total").GetInt32() >= 1);
        var job = page.GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetString() == jobId);

        Assert.Equal("implement", job.GetProperty("kind").GetString());
        Assert.Equal("high", job.GetProperty("priority").GetString());
        Assert.Equal("Queued", job.GetProperty("status").GetString());
        Assert.Equal("Add login page", job.GetProperty("title").GetString());
        Assert.True(IsNull(job, "node"), "node is null or left out until a computer claims the job");
        Assert.Equal(0, job.GetProperty("attemptCount").GetInt32());
        Assert.Equal(3, job.GetProperty("maxAttempts").GetInt32());
        Assert.True(job.GetProperty("createdAt").TryGetDateTimeOffset(out _));
        Assert.True(IsNull(job, "startedAt"));
        Assert.Equal(JsonValueKind.Array, job.GetProperty("dependsOn").ValueKind);
        // L2-036 AC7: the row shows repo@ref under the title.
        var repository = job.GetProperty("repository");
        Assert.Equal("https://github.com/example/app.git", repository.GetProperty("url").GetString());
        Assert.Equal("main", repository.GetProperty("ref").GetString());

        var self = await client.GetFromJsonAsync<JsonElement>("/api/node");
        Assert.True(Guid.TryParse(self.GetProperty("nodeId").GetString(), out _));
        Assert.False(string.IsNullOrEmpty(self.GetProperty("name").GetString()));
        // L2-039 AC5: the Computers panel shows this computer's slots and whether it takes jobs.
        var settings = await client.GetFromJsonAsync<JsonElement>("/api/node/settings");
        Assert.Equal(settings.GetProperty("slots").GetInt32(), self.GetProperty("slots").GetInt32());
        Assert.Equal(settings.GetProperty("accepting").GetBoolean(), self.GetProperty("accepting").GetBoolean());
    }
}
