// Traces to: L2-260 AC2–5. Exercise real requests, SQLite and the workflow coordinator.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    [Fact]
    public async Task Local_only_run_keeps_generated_and_deferred_jobs_private_across_restart()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-local-");
        try
        {
            var request = Request(Generator(), Pause(2, 1), Card(3, 2));
            request["definition"]!["localOnly"] = true;
            Guid deferred;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var run = await Start(owner, request);
                deferred = JobId(run, 3);
                var ledger = node.Services.GetRequiredService<LedgerStore>();
                Assert.Null(ledger.GetJob(deferred));
                Succeed(node, JobId(run, 1), Tasks());
                node.Services.GetRequiredService<WorkflowService>().Tick();
                var tasks = Batch(await ReadRun(owner, run))["tasks"]!.AsArray();
                Assert.Equal(2, tasks.Count);
                Assert.All(tasks, task => Assert.NotNull(ledger.GetJob(task!["jobId"]!.GetValue<Guid>())));
                Assert.Empty(ledger.Digest());
                request["definition"]!["localOnly"] = false;
                Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Url, request)).StatusCode);
            }

            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await restarted.CreateSessionClientAsync();
            (await client.PostAsync(ContinueUrl(request["id"]!.GetValue<Guid>(), 2), null)).EnsureSuccessStatusCode();
            var store = restarted.Services.GetRequiredService<LedgerStore>();
            Assert.Equal(JobStatus.Queued, store.GetJob(deferred)!.Status);
            (await client.PostAsync($"/api/jobs/{deferred}/cancel", null)).EnsureSuccessStatusCode();
            Assert.True(store.Compact(deferred));
            var retry = await client.PostAsync($"/api/jobs/{deferred}/retry", null);
            Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
            var id = (await retry.Content.ReadFromJsonAsync<JsonObject>())!["jobId"]!.GetValue<Guid>();
            Assert.NotEqual(deferred, id);
            Assert.Empty(store.Digest());
            Assert.Empty(store.Range(restarted.Services.GetRequiredService<LocalLedger>().NodeId, 1, long.MaxValue, 100));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Local_only_schedules_and_loops_do_not_allocate_factory_sequences()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var startAt = time.GetUtcNow().AddMinutes(1);
        var job = new { title = "Local", kind = "review", prompt = "Report", localOnly = true };
        var request = Request(Loop(1));
        request["definition"]!["localOnly"] = true;
        var run = await Start(owner, request);
        Succeed(node, JobId(run, 1));
        var definition = Request(Card(1), Card(2, 1))["definition"]!;
        definition["localOnly"] = true;
        await Schedule(owner, new { startAt, job });
        await Schedule(owner, new { startAt, definition });
        time.Advance(TimeSpan.FromSeconds(61));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Equal(5, (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["total"]!.GetValue<int>());
        Assert.Empty(node.Services.GetRequiredService<LedgerStore>().Digest());
    }
}
