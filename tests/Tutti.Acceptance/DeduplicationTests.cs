// Traces to: L2-021
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public class DeduplicationTests(TestNode node) : IClassFixture<TestNode>
{
    private async Task<(HttpStatusCode Status, Guid JobId, bool Deduplicated)> Post(JsonObject draft)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", draft);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, body.GetProperty("jobId").GetGuid(), body.GetProperty("deduplicated").GetBoolean());
    }

    private int Created() => node.Services.GetRequiredService<LedgerStore>().CountEvents();

    // L2-021 AC1: the identical draft returns the queued job, and no JobCreated is written.
    [Fact]
    public async Task Identical_draft_returns_the_active_job()
    {
        var draft = SubmitJobTests.ValidDraft();
        var first = await Post(draft);
        var events = Created();

        var second = await Post((JsonObject)draft.DeepClone());

        Assert.Equal(HttpStatusCode.Accepted, second.Status);
        Assert.Equal(first.JobId, second.JobId);
        Assert.True(second.Deduplicated);
        Assert.Equal(events, Created());
    }

    [Fact]
    public async Task Dedup_key_identifies_the_job_whatever_the_prompt()
    {
        var draft = SubmitJobTests.ValidDraft();
        draft["dedupKey"] = $"nightly-{Guid.NewGuid()}";
        var first = await Post(draft);

        var other = (JsonObject)draft.DeepClone();
        other["prompt"] = "A different prompt";
        var second = await Post(other);

        Assert.Equal(first.JobId, second.JobId);
        Assert.True(second.Deduplicated);
    }

    [Fact]
    public async Task Different_ref_is_a_different_job()
    {
        var draft = SubmitJobTests.ValidDraft();
        var first = await Post(draft);
        var other = (JsonObject)draft.DeepClone();
        other["repository"]!["ref"] = "develop";

        var second = await Post(other);

        Assert.NotEqual(first.JobId, second.JobId);
        Assert.False(second.Deduplicated);
    }

    // L2-021 AC2: a matching job that already succeeded does not stop a new one.
    [Fact]
    public async Task Finished_job_does_not_deduplicate()
    {
        var draft = SubmitJobTests.ValidDraft();
        var first = await Post(draft);
        var store = node.Services.GetRequiredService<LedgerStore>();
        var runner = Guid.NewGuid();
        store.Append(new JobClaimed { JobId = first.JobId, Origin = runner, Sequence = 1, Timestamp = long.MaxValue - 2, Node = runner });
        store.Append(new JobCompleted { JobId = first.JobId, Origin = runner, Sequence = 2, Timestamp = long.MaxValue - 1, Node = runner, Outcome = JobOutcome.Succeeded });
        Assert.Equal(JobStatus.Succeeded, store.GetJob(first.JobId)!.Status);

        var second = await Post((JsonObject)draft.DeepClone());

        Assert.NotEqual(first.JobId, second.JobId);
        Assert.False(second.Deduplicated);
    }
}
