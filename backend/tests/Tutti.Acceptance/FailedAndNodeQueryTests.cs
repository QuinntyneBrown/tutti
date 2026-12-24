// Traces to: L2-262, L2-036
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

/// <summary>
/// Verifies the backend query contract used by the Failed status tab and Computer filter on /jobs (L2-262).
/// </summary>
public class FailedAndNodeQueryTests
{
    private static readonly Guid MachineA = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid MachineB = Guid.Parse("22222222-2222-4222-8222-222222222222");

    private static Guid Seed(LedgerStore store, long t, JobStatus status, Guid? executor, string title)
    {
        var id = Guid.NewGuid();
        store.Append(new JobCreated
        {
            JobId = id,
            Origin = MachineA,
            Sequence = t * 4,
            Timestamp = t * 10,
            Draft = new JobDraft { Kind = JobKind.Implement, Title = title, Prompt = "p" },
        });
        if (executor is { } node)
        {
            store.Append(new JobClaimed { JobId = id, Origin = node, Sequence = t * 4 + 1, Timestamp = t * 10 + 1, Node = node });
        }
        if (status == JobStatus.Succeeded)
        {
            store.Append(new JobCompleted { JobId = id, Origin = executor ?? MachineA, Sequence = t * 4 + 2, Timestamp = t * 10 + 2, Node = executor ?? MachineA, Outcome = JobOutcome.Succeeded, Summary = "ok", ExitCode = 0 });
        }
        else if (status == JobStatus.Failed)
        {
            store.Append(new JobCompleted { JobId = id, Origin = executor ?? MachineA, Sequence = t * 4 + 2, Timestamp = t * 10 + 2, Node = executor ?? MachineA, Outcome = JobOutcome.Failed, Summary = "boom", ExitCode = 1 });
        }
        return id;
    }

    private static async Task<JsonElement> Get(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Guid[] Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("jobId").GetGuid()).ToArray();

    // L2-262 AC1 & AC2: failed jobs older than the newest 50 done jobs remain queryable and filterable by node.
    [Fact]
    public async Task Failed_and_node_queries_return_older_jobs_newest_first_with_cursor_paging()
    {
        await using var node = new TestNode();
        var client = node.CreateClient();
        var store = node.Services.GetRequiredService<LedgerStore>();

        var olderFailedB = Seed(store, 1, JobStatus.Failed, MachineB, "Older failed on B");
        var olderFailedA = Seed(store, 2, JobStatus.Failed, MachineA, "Older failed on A");
        for (var t = 3; t <= 58; t++)
            Seed(store, t, JobStatus.Succeeded, MachineA, $"Succeeded {t}");

        var donePage = await Get(client, "/api/jobs?status=done&limit=50");
        Assert.Equal(58, donePage.GetProperty("total").GetInt32());
        Assert.DoesNotContain(olderFailedB, Ids(donePage));

        var failedPage = await Get(client, "/api/jobs?status=failed&limit=50");
        Assert.Equal(2, failedPage.GetProperty("total").GetInt32());
        Assert.Equal([olderFailedA, olderFailedB], Ids(failedPage));

        var failedOnB = await Get(client, $"/api/jobs?status=failed&node={MachineB}&limit=50");
        Assert.Equal(1, failedOnB.GetProperty("total").GetInt32());
        Assert.Equal([olderFailedB], Ids(failedOnB));

        var doneOnB = await Get(client, $"/api/jobs?status=done&node={MachineB}&limit=50");
        Assert.Equal(1, doneOnB.GetProperty("total").GetInt32());
        Assert.Equal([olderFailedB], Ids(doneOnB));
    }
}
