// Traces to: L2-026 AC1-AC2 (recover interrupted jobs at start-up)
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class StartupRecoveryTests
{
    /// <summary>Starts a node on the data folder, submits a job whose run never ends, and stops the node mid-run, like a kill.</summary>
    private static async Task<(string Data, Guid Job, Guid Node)> InterruptedRunAsync(int maxAttempts)
    {
        var data = TestNode.NewDataDirectory();
        var node = TestNode.WithData(data);
        node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ([], new AgentRunResult(0, false));
        };
        await node.InstallFakeAgentAsync();
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Interrupted", ["prompt"] = $"Run {Guid.NewGuid()}", ["maxAttempts"] = maxAttempts,
        });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)?.Status == JobStatus.Running && store.GetJob(id)?.StartedAt is not null);
        var self = node.Services.GetRequiredService<LocalLedger>().NodeId;
        await node.KillAsync(); // no graceful stop (L2-041): the run is left Running, as after a crash
        return (data, id, self);
    }

    // L2-026 AC1: on restart the node requeues its interrupted run, using the attempt, before it claims anything.
    [Fact]
    public async Task A_restarted_node_requeues_its_interrupted_run_before_claiming()
    {
        var (data, id, self) = await InterruptedRunAsync(maxAttempts: 3);

        await using var node = TestNode.WithData(data);
        await node.InstallFakeAgentAsync();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.EventsFor(id).OfType<JobRequeued>().Any());

        var events = store.EventsFor(id);
        var requeue = events.OfType<JobRequeued>().Single();
        Assert.Equal(self, requeue.Node);
        Assert.Equal("interrupted", requeue.Reason);
        Assert.True(requeue.ConsumesAttempt);
        var claimsAfter = events.OfType<JobClaimed>().Where(c => c.Timestamp > requeue.Timestamp);
        Assert.All(claimsAfter, c => Assert.True(c.Sequence > requeue.Sequence));
        Assert.Equal(1, store.GetJob(id)!.AttemptCount);
        await TestNode.Eventually(() => store.GetJob(id)?.Status == JobStatus.Succeeded); // the fresh run completes
    }

    // L2-026 AC2: on the last attempt the interrupted job fails.
    [Fact]
    public async Task A_restarted_node_fails_an_interrupted_run_on_its_last_attempt()
    {
        var (data, id, self) = await InterruptedRunAsync(maxAttempts: 1);

        await using var node = TestNode.WithData(data);
        _ = node.Server;
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)?.Status == JobStatus.Failed);

        var job = store.GetJob(id)!;
        Assert.Equal("Interrupted by node restart", job.Result?.Summary);
        Assert.Equal(self, store.EventsFor(id).OfType<JobCompleted>().Single().Node);
        Assert.Empty(store.EventsFor(id).OfType<JobRequeued>());
    }
}
