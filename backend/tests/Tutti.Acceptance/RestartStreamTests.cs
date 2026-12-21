// Traces to: L2-041 AC2, AC4. Stop the real web host with a viewer connected (L2-033, L2-038, L2-070).
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tutti.Acceptance.Support;
using Tutti.Node.Hosting;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

public sealed class RestartStreamTests
{
    [Theory]
    [InlineData("events")]
    [InlineData("jobs/{id}/output")]
    [InlineData("jobs/{id}/events")]
    [InlineData("jobs/{id}/output", true)]
    public async Task Live_views_disconnect_before_the_worker_finishes_or_requeues(string path, bool finish = false)
    {
        await using var node = new TestNode();
        if (finish) node.WithSetting("Tutti:Service:StopGrace", "00:00:30");
        node.OnRealPort(); // Kestrel waits for live HTTP requests before stopping hosted services.
        await node.InstallFakeAgentAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            started.SetResult();
            await done.Task.WaitAsync(ct);
            return (["finished during shutdown"], new AgentRunResult(0, false));
        };
        using var http = path.EndsWith("/events", StringComparison.Ordinal)
            ? Bearer(node, (await TokenAsync(node, "Reader")).Token)
            : await node.CreateSessionClientAsync();
        var id = await SubmitAsync(http);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var store = node.Services.GetRequiredService<LedgerStore>();
        var host = node.Services.GetRequiredService<IHost>();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/" + path.Replace("{id}", id.ToString()));
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);

        var stopped = host.StopAsync();
        try
        {
            // A disappearing server must not tell a follower the job is finished.
            var body = await response.Content.ReadAsStringAsync().WaitAsync(TimeSpan.FromSeconds(4));
            Assert.DoesNotContain("event: end", body);
            if (finish)
            {
                await TestNode.Eventually(() => node.Logs.Messages.Any(m => m.Contains("Stopping: waiting up to 30 s")));
                Assert.Equal(JobStatus.Running, store.GetJob(id)!.Status);
                done.SetResult();
            }
            await stopped.WaitAsync(TimeSpan.FromSeconds(4));
            if (finish)
            {
                Assert.Equal(JobStatus.Succeeded, store.GetJob(id)!.Status);
                Assert.Empty(store.EventsFor(id).OfType<JobRequeued>());
                return;
            }
            var requeue = Assert.Single(store.EventsFor(id).OfType<JobRequeued>());
            Assert.Equal(NodeShutdown.StoppingReason, requeue.Reason);
            Assert.False(requeue.ConsumesAttempt);
            Assert.Equal(JobStatus.Queued, store.GetJob(id)!.Status);
            Assert.Equal(0, store.GetJob(id)!.AttemptCount);
        }
        finally
        {
            done.TrySetResult();
            response.Dispose();
            await stopped.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
