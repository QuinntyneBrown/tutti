// Traces to: L2-036, L2-053
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public class QueryJobsTests
{
    private static readonly Guid Peer = Guid.Parse("00000000-0000-4000-8000-0000000000ee");

    /// <summary>Writes a job straight into the ledger; done jobs are cancelled at <paramref name="t"/> + 1.</summary>
    private static Guid Seed(LedgerStore store, long t, bool done, JobKind kind = JobKind.Implement, string title = "Job")
    {
        var id = Guid.NewGuid();
        store.Append(new JobCreated { JobId = id, Origin = Peer, Sequence = t * 2, Timestamp = t * 10, Draft = new JobDraft { Kind = kind, Title = title, Prompt = "p" } });
        if (done) store.Append(new JobCancelled { JobId = id, Origin = Peer, Sequence = t * 2 + 1, Timestamp = t * 10 + 1 });
        return id;
    }

    private static async Task<JsonElement> Get(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Guid[] Ids(JsonElement page) => page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("jobId").GetGuid()).ToArray();

    // L2-036 AC3 (API): the 50 newest Done jobs, then the next page from the cursor.
    [Fact]
    public async Task Done_jobs_page_newest_first()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var done = Enumerable.Range(1, 60).Select(t => Seed(store, t, done: true)).ToArray();
        Seed(store, 100, done: false);

        var first = await Get(client, "/api/jobs?status=done");
        Assert.Equal(60, first.GetProperty("total").GetInt32());
        Assert.Equal(done.Reverse().Take(50), Ids(first));

        var cursor = first.GetProperty("nextCursor").GetString();
        var second = await Get(client, $"/api/jobs?status=done&cursor={Uri.EscapeDataString(cursor!)}");
        Assert.Equal(done.Reverse().Skip(50), Ids(second));
        Assert.False(second.TryGetProperty("nextCursor", out var next) && next.ValueKind == JsonValueKind.String);
    }

    [Fact]
    public async Task Filters_by_status_kind_and_text()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var review = Seed(store, 1, done: false, JobKind.Review, "Review the login page");
        var implement = Seed(store, 2, done: false, JobKind.Implement, "Build the login page");
        Seed(store, 3, done: true, JobKind.Review, "Old review");

        Assert.Equal([review], Ids(await Get(client, "/api/jobs?status=queued&kind=review")));
        Assert.Equal([implement, review], Ids(await Get(client, "/api/jobs?q=LOGIN")));
        Assert.Equal(3, (await Get(client, "/api/jobs")).GetProperty("total").GetInt32());

        var invalid = await client.GetAsync("/api/jobs?status=sleeping");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Reads_one_job_and_404_for_unknown()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var id = Seed(node.Services.GetRequiredService<LedgerStore>(), 1, done: false, title: "One job");

        var job = await Get(client, $"/api/jobs/{id}");
        Assert.Equal("Queued", job.GetProperty("status").GetString());
        Assert.Equal("One job", job.GetProperty("draft").GetProperty("title").GetString());
        Assert.Equal("implement", job.GetProperty("draft").GetProperty("kind").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/jobs/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/jobs/{Guid.NewGuid()}/events")).StatusCode);
    }

    // L2-053 AC2: every ledger event for the job, in deterministic order, with origin and time.
    [Fact]
    public async Task Events_are_returned_in_ledger_order()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var id = Guid.NewGuid();
        var other = Guid.Parse("00000000-0000-4000-8000-000000000001");
        // stored out of order; two events share a timestamp, so the origin breaks the tie
        store.Append(new JobClaimed { JobId = id, Origin = Peer, Sequence = 2, Timestamp = 50, Node = Peer });
        store.Append(new JobClaimIntent { JobId = id, Origin = Peer, Sequence = 1, Timestamp = 40, Node = Peer });
        store.Append(new JobClaimIntent { JobId = id, Origin = other, Sequence = 1, Timestamp = 40, Node = other });
        store.Append(new JobCreated { JobId = id, Origin = Peer, Sequence = 9, Timestamp = 30, Draft = new JobDraft { Title = "t", Prompt = "p" } });

        var events = (await Get(client, $"/api/jobs/{id}/events")).EnumerateArray().ToArray();

        Assert.Equal(["JobCreated", "JobClaimIntent", "JobClaimIntent", "JobClaimed"], events.Select(e => e.GetProperty("type").GetString()));
        Assert.Equal(other, events[1].GetProperty("origin").GetGuid());
        Assert.True(events[0].TryGetProperty("at", out _));
    }
}
