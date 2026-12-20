// Traces to: L2-020 AC1 (visible on every online peer within 1 s), L2-033 AC1 (a peer's change), L2-018 AC1 (peers receive it)
using System.Net.Http.Headers;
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
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class LedgerReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public LedgerReplicationTests() => _network = new SimulatedNetwork(_time, seed: 44);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name)
    {
        var node = new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio);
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

    /// <summary>
    /// Drives node time for a step whose node-time budget is asserted (L2-020 AC1, L2-033 AC1). <see cref="Drive{T}"/>
    /// moves the clock 20 ms every couple of real milliseconds whether or not the nodes have finished their real work, so a
    /// real stall (a SQLite commit waiting on a busy disk, a loaded CPU) is charged to node time ten times over: a 400 ms
    /// stall reads as 1 s of replication that needed no timer at all (084). This waits up to <see cref="Settle"/> of real
    /// time for the work before each step, so only time the protocol really waits on its own clock is counted.
    /// </summary>
    private async Task<T> DriveSettled<T>(Task<T> task, int stepMs = 20, int maxMs = 30_000)
    {
        var moved = 0;
        while (await Task.WhenAny(task, Task.Delay(Settle)) != task)
        {
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
        return await task;
    }

    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(100);

    private Task DriveSettled(Func<bool> condition) => DriveSettled(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }));

    /// <summary>Three members that see each other online.</summary>
    private async Task<TestNode[]> FactoryOfThreeAsync()
    {
        var nodes = new[] { Node("a"), Node("b"), Node("c") };
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 2));
        return nodes;
    }

    private static async Task<Guid> SubmitAsync(TestNode node, string prompt)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement",
            ["title"] = "Replicate me",
            ["prompt"] = prompt,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    // L2-020 AC1: a job created on one node is visible on every online peer within 1 s.
    [Fact]
    public async Task A_new_job_is_visible_on_every_online_peer_within_one_second()
    {
        var (a, b, c) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;

        var posted = _time.GetUtcNow();
        var id = await SubmitAsync(a, $"Replicate {Guid.NewGuid()}");
        await DriveSettled(() => JobOn(b, id) is not null && JobOn(c, id) is not null);

        Assert.True(_time.GetUtcNow() - posted < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - posted).TotalMilliseconds} ms of node time");
        foreach (var peer in new[] { b, c })
        {
            var job = JobOn(peer, id)!;
            Assert.Equal(JobStatus.Queued, job.Status);
            Assert.Equal("Replicate me", job.Draft.Title);
            Assert.Equal(a.Services.GetRequiredService<LocalLedger>().NodeId, job.CreatedBy);
        }
    }

    // L2-015 with L2-020 AC1: an event too large for one datagram travels as a chunked transfer.
    [Fact]
    public async Task A_job_with_a_large_prompt_replicates_as_a_transfer()
    {
        var (a, b, c) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;
        var prompt = string.Concat(Enumerable.Repeat("Large prompt line. ", 3000)); // ~57 KB

        var posted = _time.GetUtcNow();
        var id = await SubmitAsync(a, prompt);
        await DriveSettled(() => JobOn(b, id) is not null && JobOn(c, id) is not null);

        Assert.True(_time.GetUtcNow() - posted < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - posted).TotalMilliseconds} ms of node time");
        Assert.Equal(prompt, JobOn(b, id)!.Draft.Prompt);
        Assert.Equal(prompt, JobOn(c, id)!.Draft.Prompt);
    }

    private static async Task AcceptJobsAsync(TestNode node)
    {
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
    }

    // Later events of a job replicate too, so every node computes the same state (L2-016), and the claim
    // protocol (050) lets exactly one of the accepting nodes run it.
    [Fact]
    public async Task A_run_on_one_node_is_seen_by_its_peers_and_not_repeated()
    {
        var (a, b, c) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;
        await AcceptJobsAsync(a);
        await AcceptJobsAsync(b);

        var id = await SubmitAsync(a, $"Run me {Guid.NewGuid()}");
        await Drive(() => JobOn(a, id)?.Status.IsTerminal() == true && JobOn(b, id)?.Status.IsTerminal() == true);
        var runner = new[] { a, b }.Single(n => n.Services.GetRequiredService<FakeAgentRunner>().Runs.Count == 1);
        var final = JobOn(runner, id)!;
        static (JobStatus, Guid?, long) View(JobState? j) => j is null ? default : (j.Status, j.Node, j.UpdatedTimestamp);
        await Drive(() => View(JobOn(b, id)) == View(final) && View(JobOn(c, id)) == View(final));

        Assert.Equal(runner.Services.GetRequiredService<LocalLedger>().NodeId, final.Node);
        Assert.Equal(1, a.Services.GetRequiredService<FakeAgentRunner>().Runs.Count + b.Services.GetRequiredService<FakeAgentRunner>().Runs.Count);
        Assert.Equal(JobStatus.Succeeded, final.Status);
        Assert.Equal(
            a.Services.GetRequiredService<LedgerStore>().EventsFor(id).Select(e => (e.Origin, e.Sequence)),
            b.Services.GetRequiredService<LedgerStore>().EventsFor(id).Select(e => (e.Origin, e.Sequence)));
    }

    // L2-033 AC1: a UI connected to this node hears of a job created on a peer within 1 s.
    [Fact]
    public async Task A_peers_new_job_is_announced_on_the_local_event_stream()
    {
        var (a, b, _) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;
        var client = await b.CreateSessionClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/events");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        using var events = new SseReader(await response.Content.ReadAsStreamAsync());
        Assert.Equal("ready", (await events.NextAsync()).Name);

        var posted = _time.GetUtcNow();
        var id = await SubmitAsync(a, $"Announce me {Guid.NewGuid()}");
        while (true)
        {
            var (name, data) = await DriveSettled(events.NextAsync(timeoutMs: 20_000));
            if (name != "data-changed") continue;
            var scopes = JsonDocument.Parse(data).RootElement.GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).ToArray();
            if (!scopes.Contains($"job:{id}")) continue;
            Assert.Contains("jobs", scopes);
            break;
        }
        Assert.True(_time.GetUtcNow() - posted < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - posted).TotalMilliseconds} ms of node time");
    }
}
