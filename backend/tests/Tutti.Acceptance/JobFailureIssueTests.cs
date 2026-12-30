// Traces to: L2-334 AC1–3
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class JobFailureIssueTests
{
    [Fact]
    public async Task Requeue_success_cancellation_and_remote_failure_do_not_file()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        foreach (var status in new[] { JobStatus.Queued, JobStatus.Succeeded, JobStatus.Cancelled, JobStatus.Failed })
        {
            var id = Guid.NewGuid();
            var worker = status == JobStatus.Failed ? Guid.NewGuid() : ledger.NodeId;
            ledger.Record(new JobCreated { JobId = id, Draft = new() { Prompt = id.ToString() } });
            ledger.Record(new JobClaimed { JobId = id, Node = worker });
            if (status == JobStatus.Queued)
                ledger.Record(new JobRequeued { JobId = id, Node = worker });
            else if (status == JobStatus.Cancelled)
                ledger.Record(new JobCancelled { JobId = id });
            else
                ledger.Record(new JobCompleted { JobId = id, Node = worker,
                    Outcome = status == JobStatus.Failed ? JobOutcome.Failed : JobOutcome.Succeeded });
            Assert.Equal(status, node.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status);
        }
        Assert.Empty((await client.GetFromJsonAsync<string[]>("/api/issues"))!);
    }

    [Fact]
    public async Task Unwritable_issue_folder_preserves_job_failure()
    {
        await using var node = new TestNode();
        File.WriteAllText(Path.Combine(node.DataDirectory, "issues"), "occupied");
        var client = await node.CreateSessionClientAsync();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var id = Guid.NewGuid();
        ledger.Record(new JobCreated { JobId = id });
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
        Assert.Equal(JobStatus.Failed, node.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status);
        var response = await client.PostAsJsonAsync("/api/issues", new { title = "Test", description = "Details" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Worker_files_one_report_for_a_terminal_failure()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["build broke"], new AgentRunResult(7, false)));
        await node.InstallFakeAgentAsync();
        var result = await client.PostAsJsonAsync("/api/jobs", new { title = "Build", prompt = "private input", maxAttempts = 1 });
        var id = (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => ledger.GetJob(id)?.Status == JobStatus.Failed);
        var job = ledger.GetJob(id)!;
        node.Services.GetRequiredService<LocalLedger>().Record(new JobHeartbeat { JobId = id, Node = job.Node!.Value });
        var reports = await client.GetFromJsonAsync<string[]>("/api/issues");
        var report = await client.GetStringAsync(Assert.Single(reports!));
        Assert.Contains(id.ToString(), report);
        Assert.Contains(job.Node.ToString()!, report);
        Assert.Contains("Exit code: 7", report);
        Assert.Contains("build broke", report);
        Assert.DoesNotContain("private input", report);
    }

    [Fact]
    public async Task Owner_can_file_and_read_a_redacted_issue()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var body = new { title = "Checkout failure", description = "Bearer abcdefghijklmnopqrstuvwxyz" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync("/api/issues")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/issues", new { title = " ", description = "x" })).StatusCode);
        var response = await client.PostAsJsonAsync("/api/issues", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var text = await client.GetStringAsync(response.Headers.Location);
        Assert.Contains(body.title, text);
        Assert.Contains("[REDACTED]", text);
        Assert.DoesNotContain(body.description, text);
        client.DefaultRequestHeaders.Remove("X-CSRF-Token");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/issues", body)).StatusCode);
    }
}
