// Traces to: L2-027 AC1 (cancel a peer's running job), AC2 (409 for a finished job), AC4 (404 for an unknown job)
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class CancelJobTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public CancelJobTests() => _network = new SimulatedNetwork(_time, seed: 54);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name, bool member = true)
    {
        var node = new TestNode().OnNetwork(_network, _time, name);
        if (member) node.JoinFactory(Studio);
        _nodes.Add(node);
        return node;
    }

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 20, int maxMs = 30_000)
    {
        var moved = 0;
        while (!task.IsCompleted)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
        return await task;
    }

    private Task Drive(Func<bool> condition) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }));

    private static async Task AcceptAsync(TestNode node) =>
        (await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();

    private static async Task<Guid> SubmitAsync(TestNode node, string title = "Cancel me")
    {
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs",
            new JsonObject { ["title"] = title, ["prompt"] = $"{title} {Guid.NewGuid()}" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static async Task<HttpResponseMessage> CancelAsync(TestNode node, Guid id) =>
        await (await node.CreateSessionClientAsync()).PostAsync($"/api/jobs/{id}/cancel", null);

    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    // L2-027 AC1: a job running on a peer, cancelled from another node, is Cancelled everywhere within 7 s and its agent is stopped.
    [Fact]
    public async Task Cancelling_a_peers_running_job_stops_its_agent_and_cancels_it_everywhere()
    {
        var a = Node("a");
        var b = Node("b");
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        b.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { stopped.TrySetResult(); }
            return (["stopped"], new AgentRunResult(-1, false));
        };
        await b.InstallFakeAgentAsync();
        await AcceptAsync(b);

        var id = await SubmitAsync(a);
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Running && b.Services.GetRequiredService<JobWorker>().RunningCount == 1);

        var asked = _time.GetUtcNow();
        var response = await CancelAsync(a, id);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Cancelled && JobOn(b, id)?.Status == JobStatus.Cancelled && stopped.Task.IsCompleted);
        Assert.True(_time.GetUtcNow() - asked < TimeSpan.FromSeconds(7), $"took {(_time.GetUtcNow() - asked).TotalMilliseconds} ms of node time");

        await Drive(() => b.Services.GetRequiredService<JobWorker>().RunningCount == 0);
        var events = JobOn(a, id) is not null ? a.Services.GetRequiredService<LedgerStore>().EventsFor(id) : [];
        Assert.Contains(events, e => e is JobCancelled c && c.Origin == b.Services.GetRequiredService<LocalLedger>().NodeId);
        Assert.DoesNotContain(events, e => e is JobCompleted);
        Assert.Equal("cancelled", JobOn(b, id)!.Reason);

        var isolated = await SubmitAsync(a, "Across a partition");
        await Drive(() => JobOn(a, isolated)?.StartedAt != null);
        _network.Partition(["a"], ["b"]);
        Assert.Equal(HttpStatusCode.Accepted, (await CancelAsync(a, isolated)).StatusCode);
        var requested = JobOn(a, isolated)!.CancelRequestedAt;
        Assert.NotNull(requested);
        await CancelAsync(a, isolated);
        Assert.Equal(requested, JobOn(a, isolated)!.CancelRequestedAt);
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Offline));
        Assert.Equal(JobStatus.Running, JobOn(a, isolated)!.Status);
        var restored = _time.GetUtcNow();
        _network.Heal();
        await Drive(() => JobOn(a, isolated)?.Status == JobStatus.Cancelled);
        Assert.True(_time.GetUtcNow() - restored < TimeSpan.FromSeconds(7));
        Assert.Single(b.Services.GetRequiredService<LedgerStore>().EventsFor(isolated).OfType<JobCancelled>());
    }

    // L2-027: a queued job is cancelled at once, and the response gives the new state.
    [Fact]
    public async Task Cancelling_a_queued_job_cancels_it_at_once()
    {
        var a = Node("a", member: false);
        var id = await SubmitAsync(a);

        var response = await CancelAsync(a, id);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, body.GetProperty("jobId").GetGuid());
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.Equal(JobStatus.Cancelled, JobOn(a, id)!.Status);
    }

    // L2-027 AC2: a finished job cannot be cancelled.
    [Fact]
    public async Task Cancelling_a_succeeded_job_is_a_conflict()
    {
        var a = Node("a", member: false);
        await a.InstallFakeAgentAsync();
        var id = await SubmitAsync(a);
        await TestNode.Eventually(() => JobOn(a, id)?.Status == JobStatus.Succeeded);

        var response = await CancelAsync(a, id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("The job has already finished", problem.GetProperty("title").GetString());
        Assert.Equal(JobStatus.Succeeded, JobOn(a, id)!.Status);
    }

    // L2-027 AC4: cancelling an unknown job is 404.
    [Fact]
    public async Task Cancelling_an_unknown_job_is_not_found()
    {
        var a = Node("a", member: false);
        var response = await CancelAsync(a, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
