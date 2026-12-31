// Traces to: L2-027 AC3 (retry a failed job as a new job with retryOf)
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class RetryJobTests : IAsyncDisposable
{
    private readonly TestNode _node = new();

    public ValueTask DisposeAsync() => _node.DisposeAsync();

    private async Task<Guid> SubmitAsync()
    {
        var response = await (await _node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Fix the bug", ["prompt"] = $"Fix it {Guid.NewGuid()}", ["priority"] = "high", ["maxAttempts"] = 1,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private async Task<HttpResponseMessage> RetryAsync(Guid id) =>
        await (await _node.CreateSessionClientAsync()).PostAsync($"/api/jobs/{id}/retry", null);

    private JobState? Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    // L2-027 AC3: a Failed job is retried as a new job with the same draft and retryOf the original.
    [Fact]
    public async Task Retrying_a_failed_job_creates_a_new_job_linked_to_it()
    {
        var original = await SubmitAsync();
        // Replay a historical failure. Live workers now repair these automatically (L2-351).
        var ledger = _node.Services.GetRequiredService<LocalLedger>();
        var worker = Guid.NewGuid();
        ledger.Record(new JobClaimed { JobId = original, Node = worker });
        ledger.Record(new JobCompleted { JobId = original, Node = worker, Outcome = JobOutcome.Failed, Summary = "boom" });
        Assert.Equal(JobStatus.Failed, Job(original)!.Status);

        var response = await RetryAsync(original);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var retry = body.GetProperty("jobId").GetGuid();
        Assert.NotEqual(original, retry);
        Assert.Equal($"/api/jobs/{retry}", response.Headers.Location?.ToString());
        var job = Job(retry)!;
        Assert.Equal(original, job.RetryOf);
        Assert.Equal(JsonSerializer.Serialize(Job(original)!.Draft), JsonSerializer.Serialize(job.Draft));
        Assert.Equal(0, job.AttemptCount);
        Assert.Equal(original.ToString(), (await (await _node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{retry}"))
            .GetProperty("retryOf").GetString());
    }

    // L2-027: a Cancelled job can be retried too.
    [Fact]
    public async Task Retrying_a_cancelled_job_creates_a_new_job()
    {
        var original = await SubmitAsync();
        (await (await _node.CreateSessionClientAsync()).PostAsync($"/api/jobs/{original}/cancel", null)).EnsureSuccessStatusCode();

        var response = await RetryAsync(original);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var retry = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.Equal(original, Job(retry)!.RetryOf);
        Assert.Equal(JobStatus.Queued, Job(retry)!.Status);
    }

    // Only Failed and Cancelled jobs can be retried; an unknown job is 404.
    [Fact]
    public async Task Retrying_an_active_job_is_a_conflict_and_an_unknown_job_is_not_found()
    {
        var queued = await SubmitAsync();

        var conflict = await RetryAsync(queued);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("Only a failed or cancelled job can be retried",
            (await conflict.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await RetryAsync(Guid.NewGuid())).StatusCode);
    }
}
