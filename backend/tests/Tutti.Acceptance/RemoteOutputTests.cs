// Traces to: L2-038 AC1 (jobs running on a peer), L2-083 AC5 (a client following its job on a peer)
using System.Net;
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
using Tutti.Node.Output;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class RemoteOutputTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public RemoteOutputTests() => _network = new SimulatedNetwork(_time, seed: 63);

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

    /// <summary>Moves the shared clock in small steps until the task is done, letting background loops run.</summary>
    private async Task<T> Drive<T>(Task<T> task, int stepMs = 50, int maxMs = 30_000)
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

    /// <summary>The next event, skipping keepalive comments, while the clock moves.</summary>
    private async Task<(string Name, string Data)> NextEvent(SseReader stream)
    {
        while (true)
        {
            var next = await _time.DriveSettled(stream.NextAsync(timeoutMs: 20_000));
            if (!next.Name.StartsWith(':')) return next;
        }
    }

    private static async Task<SseReader> OpenStreamAsync(TestNode node, Guid id)
    {
        var client = await node.CreateSessionClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{id}/output");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return new SseReader(await response.Content.ReadAsStreamAsync());
    }

    private static string[] Texts(string data) =>
        JsonDocument.Parse(data).RootElement.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("text").GetString()!).ToArray();

    /// <summary>B runs a job that writes one line, then waits for the gate before writing another; A sees B run it.</summary>
    private async Task<(TestNode A, TestNode B, Guid Job, TaskCompletionSource Gate)> PeerRunsAJobAsync()
    {
        var a = Node("a");
        var b = Node("b");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        b.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, _) =>
        {
            await write("Cloned ledger at main");
            await gate.Task;
            await write("Running tests");
            return new AgentRunResult(0, false);
        };
        await b.InstallFakeAgentAsync();
        var client = await b.CreateSessionClientAsync();
        // L2-049: a member runs jobs once its owner turns accepting on.
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).StatusCode);
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement",
            ["title"] = "Stream output from a peer",
            ["prompt"] = $"Print things {Guid.NewGuid()}",
        });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var log = b.Services.GetRequiredService<OutputLog>();
        var peers = a.Services.GetRequiredService<PeerTable>();
        await Drive(() => log.Read(id).Count == 1 && peers.Snapshot().Any(p => p.RunningJobs.Contains(id)));
        return (a, b, id, gate);
    }

    // L2-038 AC1: opening a job that runs on a peer shows what it wrote, then each new line within 2 s, then the end.
    [Fact]
    public async Task Output_of_a_job_on_a_peer_streams_within_two_seconds()
    {
        var (a, _, id, gate) = await PeerRunsAJobAsync();

        using var stream = await OpenStreamAsync(a, id);
        var (name, data) = await NextEvent(stream);
        Assert.Equal("snapshot", name);
        Assert.Equal(["Cloned ledger at main"], Texts(data));

        var released = _time.GetUtcNow();
        gate.SetResult();
        (name, data) = await NextEvent(stream);
        Assert.Equal("output", name);
        Assert.Equal(["Running tests"], Texts(data));
        Assert.True(_time.GetUtcNow() - released < TimeSpan.FromSeconds(2), $"took {(_time.GetUtcNow() - released).TotalMilliseconds} ms of node time");

        Assert.Equal("end", (await NextEvent(stream)).Name);
    }

    // L2-083 AC5: a client follows its job on the computer that holds its token, while a peer runs it.
    [Fact]
    public async Task A_client_streams_its_own_job_from_a_peer()
    {
        var a = Node("a");
        var b = Node("b");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        b.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, _) =>
        {
            await write("Cloned ledger at main");
            await gate.Task;
            await write("Running tests");
            return new AgentRunResult(0, false);
        };
        await b.InstallFakeAgentAsync();
        var owner = await b.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).StatusCode);
        var (token, _) = await JobEventStreamTests.TokenAsync(a, "Laptop CLI");
        var client = JobEventStreamTests.Bearer(a, token);
        var sent = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement",
            ["title"] = "Follow a job on a peer",
            ["prompt"] = $"Print things {Guid.NewGuid()}",
        });
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        var id = (await sent.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var log = b.Services.GetRequiredService<OutputLog>();
        var peers = a.Services.GetRequiredService<PeerTable>();
        await Drive(() => log.Read(id).Count == 1 && peers.Snapshot().Any(p => p.RunningJobs.Contains(id)));

        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{id}/output");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var stream = new SseReader(await response.Content.ReadAsStreamAsync());
        var (name, data) = await NextEvent(stream);
        Assert.Equal("snapshot", name);
        Assert.Equal(["Cloned ledger at main"], Texts(data));

        gate.SetResult();
        (name, data) = await NextEvent(stream);
        Assert.Equal("output", name);
        Assert.Equal(["Running tests"], Texts(data));
        Assert.Equal("end", (await NextEvent(stream)).Name);
    }


    // Closing the drawer ends the subscription on the peer.
    [Fact]
    public async Task Closing_the_stream_unsubscribes_from_the_peer()
    {
        var (a, b, id, gate) = await PeerRunsAJobAsync();
        var publisher = b.Services.GetRequiredService<RemoteOutputPublisher>();

        var stream = await OpenStreamAsync(a, id);
        Assert.Equal("snapshot", (await NextEvent(stream)).Name);
        Assert.Equal(1, publisher.ActiveSubscriptions);

        stream.Dispose();
        await Drive(() => publisher.ActiveSubscriptions == 0);
        gate.SetResult();
    }

    // A subscriber that disappears without unsubscribing is dropped when its lease runs out.
    [Fact]
    public async Task A_subscription_lapses_when_the_subscriber_stops_renewing()
    {
        var (a, b, id, gate) = await PeerRunsAJobAsync();
        var publisher = b.Services.GetRequiredService<RemoteOutputPublisher>();

        using var stream = await OpenStreamAsync(a, id);
        Assert.Equal("snapshot", (await NextEvent(stream)).Name);
        _network.DropWhen = (from, to) => from == "a" && to == "b";

        var cut = _time.GetUtcNow();
        await Drive(() => publisher.ActiveSubscriptions == 0);
        Assert.True(_time.GetUtcNow() - cut <= RemoteOutputPublisher.Lease + TimeSpan.FromSeconds(1));
        gate.SetResult();
    }
}
