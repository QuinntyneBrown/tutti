// Traces to: L2-071
using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>The agent's output on the job's event stream (L2-071), on one computer.</summary>
public sealed class JobEventStreamOutputTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly List<IDisposable> _open = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var d in _open) d.Dispose();
        await _node.DisposeAsync();
    }

    private LedgerStore Store => _node.Services.GetRequiredService<LedgerStore>();

    internal static async Task<SseReader> FollowAsync(HttpClient http, string url, List<IDisposable> open)
    {
        var response = await JobEventStreamTests.OpenAsync(http, url);
        response.EnsureSuccessStatusCode();
        var reader = new SseReader(await response.Content.ReadAsStreamAsync());
        open.Add(reader);
        open.Add(response);
        return reader;
    }

    internal static async Task<(string Name, JsonElement Data)> NextEventAsync(SseReader reader, int timeoutMs = 5000)
    {
        while (true)
        {
            var (name, data) = await reader.NextAsync(timeoutMs);
            if (!name.StartsWith(':')) return (name, data.Length == 0 ? default : JsonDocument.Parse(data).RootElement);
        }
    }

    /// <summary>The agent writes <paramref name="before"/>, waits for the gate, then writes <paramref name="after"/>.</summary>
    private TaskCompletionSource Agent(IEnumerable<string> before, params string[] after)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, ct) =>
        {
            foreach (var line in before) await write(line);
            await gate.Task.WaitAsync(ct);
            foreach (var line in after) await write(line);
            return new AgentRunResult(0, false);
        };
        return gate;
    }

    private async Task<(HttpClient Bot, Guid Id)> RunningJobAsync(int linesWritten)
    {
        await _node.InstallFakeAgentAsync();
        var (token, _) = await JobEventStreamTests.TokenAsync(_node, "Invoice bot");
        var bot = JobEventStreamTests.Bearer(_node, token);
        var id = await JobEventStreamTests.SubmitAsync(bot);
        var log = _node.Services.GetRequiredService<Tutti.Node.Worker.OutputLog>();
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Running && log.Read(id).Count == linesWritten);
        return (bot, id);
    }

    private static string Lines(string id) => id.Split('-')[1];

    // L2-071 AC4: a late subscriber first gets the 300 lines already written, then each new one; the result comes last.
    [Fact]
    public async Task A_late_subscriber_gets_the_lines_already_written_then_each_new_one()
    {
        var written = Enumerable.Range(1, 300).Select(i => $"line {i}").ToList();
        var gate = Agent(written, "line 301");
        var (bot, id) = await RunningJobAsync(300);

        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events", _open);
        var (name, status) = await NextEventAsync(stream);
        Assert.Equal("status", name);
        Assert.Equal("Running", status.GetProperty("status").GetString());
        for (var i = 1; i <= 300; i++)
        {
            (name, var line) = await NextEventAsync(stream);
            Assert.Equal("output", name);
            Assert.Equal($"line {i}", line.GetProperty("line").GetString());
            Assert.True(line.TryGetProperty("at", out _));
            Assert.Equal(i.ToString(), Lines(stream.Id!));
        }

        gate.SetResult();
        (name, var last) = await NextEventAsync(stream);
        Assert.Equal("output", name);
        Assert.Equal("line 301", last.GetProperty("line").GetString());
        (name, var done) = await NextEventAsync(stream);
        Assert.Equal("Succeeded", done.GetProperty("status").GetString());
        Assert.Equal("301", Lines(stream.Id!));
        Assert.Equal("end", (await NextEventAsync(stream)).Name);
    }

    // L2-071 AC2: a secret the agent prints arrives redacted.
    [Fact]
    public async Task A_secret_in_the_output_arrives_redacted()
    {
        var secret = "ghp_" + new string('a', 36);
        _node.Services.GetRequiredService<FakeEnvironment>().Variables["GITHUB_TOKEN"] = secret;
        var gate = Agent([], $"token is {secret}");
        var (bot, id) = await RunningJobAsync(0);
        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events", _open);
        await NextEventAsync(stream);

        gate.SetResult();
        var (name, line) = await NextEventAsync(stream);

        Assert.Equal("output", name);
        Assert.Equal("token is [REDACTED]", line.GetProperty("line").GetString());
    }

    // L2-071 AC3: ?include=status leaves the output out.
    [Fact]
    public async Task Include_status_leaves_the_output_out()
    {
        var gate = Agent(["one", "two"], "three");
        var (bot, id) = await RunningJobAsync(2);
        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events?include=status", _open);

        gate.SetResult();
        var names = new List<string>();
        while (names.LastOrDefault() != "end") names.Add((await NextEventAsync(stream)).Name);

        Assert.Equal(["status", "status", "end"], names);
    }

    // L2-071: a stream opened while the job waits follows its output once it starts.
    [Fact]
    public async Task A_stream_opened_before_the_run_gets_its_output()
    {
        var gate = Agent(["first"], "second");
        await _node.InstallFakeAgentAsync();
        (await (await _node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = false })).EnsureSuccessStatusCode();
        var (token, _) = await JobEventStreamTests.TokenAsync(_node, "Invoice bot");
        var bot = JobEventStreamTests.Bearer(_node, token);
        var id = await JobEventStreamTests.SubmitAsync(bot);
        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events", _open);
        Assert.Equal("Queued", (await NextEventAsync(stream)).Data.GetProperty("status").GetString());

        (await (await _node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        var lines = new List<string>();
        while (lines.Count < 1)
        {
            var (name, data) = await NextEventAsync(stream);
            if (name == "output") lines.Add(data.GetProperty("line").GetString()!);
        }
        gate.SetResult();
        string? last = null;
        while (last != "end")
        {
            var (name, data) = await NextEventAsync(stream);
            if (name == "output") lines.Add(data.GetProperty("line").GetString()!);
            last = name;
        }

        Assert.Equal(["first", "second"], lines);
    }

    // L2-071: a finished job's stream gives its lines, then its final status and end.
    [Fact]
    public async Task A_finished_job_gives_its_lines_then_its_result()
    {
        var gate = Agent(["one"], "two");
        var (bot, id) = await RunningJobAsync(1);
        gate.SetResult();
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Succeeded);

        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events", _open);
        var events = new List<string>();
        while (events.LastOrDefault() != "end")
        {
            var (name, data) = await NextEventAsync(stream);
            events.Add(name == "output" ? data.GetProperty("line").GetString()! : name);
        }

        Assert.Equal(["one", "two", "status", "end"], events);
    }
}

/// <summary>L2-071 AC1: the output of a job that runs on a peer, relayed as it is written.</summary>
public sealed class JobEventStreamPeerOutputTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private readonly List<IDisposable> _open = [];
    private static readonly Tutti.Node.Factory.FactoryMembership Studio =
        new(Guid.NewGuid(), "Studio", System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    public JobEventStreamPeerOutputTests() => _network = new SimulatedNetwork(_time, seed: 71);

    public async ValueTask DisposeAsync()
    {
        foreach (var d in _open) d.Dispose();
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
        for (var moved = 0; !task.IsCompleted; moved += stepMs)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
        return await task;
    }

    [Fact]
    public async Task Each_line_from_a_peer_arrives_within_2_s_in_order()
    {
        var a = Node("a");
        var b = Node("b");
        await Drive(Task.Run(async () =>
        {
            while (!a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)) await Task.Delay(5);
            return true;
        }));
        var writtenAt = new ConcurrentDictionary<string, DateTimeOffset>();
        b.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, ct) =>
        {
            for (var i = 1; i <= 20; i++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), _time, ct);
                writtenAt[$"line {i}"] = _time.GetUtcNow();
                await write($"line {i}");
            }
            return new AgentRunResult(0, false);
        };
        await b.InstallFakeAgentAsync();
        var (token, _) = await JobEventStreamTests.TokenAsync(a, "Invoice bot");
        var bot = JobEventStreamTests.Bearer(a, token);
        var id = await JobEventStreamTests.SubmitAsync(bot);
        var stream = await JobEventStreamOutputTests.FollowAsync(bot, $"/api/jobs/{id}/events", _open);
        await JobEventStreamOutputTests.NextEventAsync(stream);

        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();

        var lines = new List<string>();
        var name = "";
        while (name != "end")
        {
            (name, var data) = await _time.DriveSettled(JobEventStreamOutputTests.NextEventAsync(stream, timeoutMs: 30_000));
            if (name != "output") continue;
            var line = data.GetProperty("line").GetString()!;
            lines.Add(line);
            Assert.True(_time.GetUtcNow() - writtenAt[line] <= TimeSpan.FromSeconds(2), $"{line} took {(_time.GetUtcNow() - writtenAt[line]).TotalMilliseconds} ms");
        }

        Assert.Equal(Enumerable.Range(1, 20).Select(i => $"line {i}"), lines);
    }
}
