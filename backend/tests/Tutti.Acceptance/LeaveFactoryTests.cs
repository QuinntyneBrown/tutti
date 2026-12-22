// Traces to: L2-006
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class LeaveFactoryTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];

    public LeaveFactoryTests() => _network = new SimulatedNetwork(_time, seed: 41);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name)
    {
        var node = new TestNode().OnNetwork(_network, _time, name);
        _nodes.Add(node);
        return node;
    }

    /// <summary>Moves the shared clock until the task ends.</summary>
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

    private Task Drive(Func<bool> condition, int maxMs = 30_000) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }), maxMs: maxMs);

    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<LocalLedger>().NodeId;

    private static PeerStatus? StatusOn(TestNode observer, TestNode peer) =>
        observer.Services.GetRequiredService<PeerTable>().Snapshot().FirstOrDefault(p => p.NodeId == IdOf(peer))?.Status;

    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    /// <summary>A creates the factory and B joins it; they see each other online.</summary>
    private async Task<(TestNode A, TestNode B)> TwoMembersAsync()
    {
        var (a, b) = (Node("a"), Node("b"));
        var ca = await a.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.Created, (await ca.PostAsJsonAsync("/api/factory", new { name = "Studio" })).StatusCode);
        var code = (await ca.GetFromJsonAsync<JsonElement>("/api/factory/join-code")).GetProperty("joinCode").GetString();
        Assert.Equal(HttpStatusCode.OK, (await (await b.CreateSessionClientAsync()).PostAsJsonAsync("/api/factory/join", new { joinCode = code })).StatusCode);
        await Drive(() => StatusOn(a, b) == PeerStatus.Online && StatusOn(b, a) == PeerStatus.Online);
        return (a, b);
    }

    private static async Task<HttpResponseMessage> LeaveAsync(TestNode node, object? body) =>
        await (await node.CreateSessionClientAsync()).PostAsync("/api/factory/leave",
            body is null ? null : new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));

    /// <summary>B accepts jobs with an agent that runs until it is stopped, and starts one.</summary>
    private async Task<(Guid JobId, TaskCompletionSource Stopped)> RunningJobOnAsync(TestNode b, TestNode a)
    {
        await b.InstallFakeAgentAsync();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        b.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            finally { stopped.TrySetResult(); }
            throw new InvalidOperationException("unreachable");
        };
        var client = await b.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "implement", ["title"] = "Long run", ["prompt"] = "Work until stopped" });
        response.EnsureSuccessStatusCode();
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Running);
        return (id, stopped);
    }

    // L2-006 AC1: leaving broadcasts Leave, peers mark the node offline within 1 s, the secret is deleted, and the factory is gone.
    [Fact]
    public async Task Leaving_tells_peers_deletes_the_secret_and_forgets_the_factory()
    {
        var (a, b) = await TwoMembersAsync();
        Assert.NotEmpty(b.Secrets.FactorySecrets);

        var left = _time.GetUtcNow();
        var response = await _time.DriveSettled(LeaveAsync(b, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await _time.DriveSettled(() => StatusOn(a, b) == PeerStatus.Offline, maxMs: 1000);
        Assert.True(_time.GetUtcNow() - left <= TimeSpan.FromSeconds(1));
        Assert.Empty(b.Secrets.FactorySecrets);
        Assert.Null(b.Services.GetRequiredService<CurrentFactory>().Membership);
        Assert.Equal(HttpStatusCode.NotFound, (await (await b.CreateSessionClientAsync()).GetAsync("/api/factory")).StatusCode);
    }

    // L2-006 AC2: with requeue, the agent stops within 5 s and the job is Queued on the peers with its attempt count unchanged.
    [Fact]
    public async Task Leaving_with_requeue_stops_the_agent_and_hands_the_job_back()
    {
        var (a, b) = await TwoMembersAsync();
        var (id, stopped) = await RunningJobOnAsync(b, a);
        var attempts = JobOn(a, id)!.AttemptCount;

        var started = _time.GetUtcNow();
        var response = await Drive(LeaveAsync(b, new { runningJobs = "requeue" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(stopped.Task.IsCompleted);
        Assert.True(_time.GetUtcNow() - started <= TimeSpan.FromSeconds(5));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, Assert.Single(body.GetProperty("requeued").EnumerateArray()).GetGuid());
        Assert.Empty(body.GetProperty("cancelled").EnumerateArray());

        await Drive(() => JobOn(a, id)?.Status == JobStatus.Queued);
        Assert.Equal(attempts, JobOn(a, id)!.AttemptCount);
        Assert.Null(JobOn(b, id)); // the leaving node's ledger is cleared
        Assert.Equal(0, b.Services.GetRequiredService<LedgerStore>().CountEvents());
    }

    // L2-006: with cancel, the job ends as Cancelled on the peers.
    [Fact]
    public async Task Leaving_with_cancel_cancels_the_running_job()
    {
        var (a, b) = await TwoMembersAsync();
        var (id, _) = await RunningJobOnAsync(b, a);

        var response = await Drive(LeaveAsync(b, new { runningJobs = "cancel" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(id, Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cancelled").EnumerateArray()).GetGuid());
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Cancelled);
    }

    // L2-006 AC3: after leaving, traffic under the old key is discarded: no peers, no ledger events.
    [Fact]
    public async Task A_node_that_left_discards_traffic_under_the_old_key()
    {
        var (a, b) = await TwoMembersAsync();
        await Drive(LeaveAsync(b, null));

        var client = await a.CreateSessionClientAsync();
        (await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "implement", ["title"] = "After", ["prompt"] = "Not for b" })).EnsureSuccessStatusCode();
        for (var i = 0; i < 100; i++) _time.Advance(TimeSpan.FromMilliseconds(50)); // 5 s of announcements and events
        await Task.Delay(100);

        Assert.Empty(b.Services.GetRequiredService<PeerTable>().Snapshot());
        Assert.Equal(0, b.Services.GetRequiredService<LedgerStore>().CountEvents());
        Assert.Null(b.Services.GetRequiredService<MeshSession>().Current);
    }

    // L2-006: after joining again, the node's new events continue its sequence instead of reusing one peers hold.
    [Fact]
    public async Task A_node_that_rejoins_continues_its_ledger_sequence()
    {
        var (a, b) = await TwoMembersAsync();
        var cb = await b.CreateSessionClientAsync();
        (await cb.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "implement", ["title"] = "Before", ["prompt"] = "One" })).EnsureSuccessStatusCode();
        var before = b.Services.GetRequiredService<LedgerStore>().MaxSequence(IdOf(b));
        Assert.True(before >= 1);

        await Drive(LeaveAsync(b, null));
        var code = (await (await a.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/factory/join-code")).GetProperty("joinCode").GetString();
        Assert.Equal(HttpStatusCode.OK, (await cb.PostAsJsonAsync("/api/factory/join", new { joinCode = code })).StatusCode);
        var response = await cb.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "implement", ["title"] = "After", ["prompt"] = "Two" });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        Assert.True(b.Services.GetRequiredService<LedgerStore>().EventsFor(id).Single().Sequence > before);
        await Drive(() => JobOn(a, id) is not null); // and the peer stores it
    }

    // L2-006: a node in no factory gets 404, and an unknown runningJobs value is refused.
    [Fact]
    public async Task Leave_refuses_a_non_member_and_an_unknown_mode()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await LeaveAsync(Node("x"), null)).StatusCode);

        var (_, b) = await TwoMembersAsync();
        var response = await LeaveAsync(b, new { runningJobs = "keep" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("runningJobs", out _));
        Assert.NotNull(b.Services.GetRequiredService<CurrentFactory>().Membership);
    }
}
