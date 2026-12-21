// Traces to: L2-024 (AC1-AC4), L2-022 AC3, L2-040 (settings fields, AC1)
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
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class NodeSettingsTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public NodeSettingsTests() => _network = new SimulatedNetwork(_time, seed: 47);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name = "a", FactoryMembership? factory = null, string? data = null)
    {
        var node = (data is null ? new TestNode() : TestNode.WithData(data)).OnNetwork(_network, _time, name);
        _nodes.Add(node);
        if (factory is not null) node.JoinFactory(factory);
        return node;
    }

    private async Task Advance(TimeSpan total, int stepMs = 50)
    {
        for (var moved = TimeSpan.Zero; moved < total; moved += TimeSpan.FromMilliseconds(stepMs))
        {
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            await Task.Delay(2);
        }
    }

    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<Tutti.Node.Storage.CurrentNode>().Identity!.NodeId;

    private static async Task<JsonElement> PeerOf(TestNode node, TestNode peer)
    {
        var peers = (await node.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/peers"))!;
        return peers.Single(p => p.GetProperty("nodeId").GetGuid() == IdOf(peer));
    }

    private static async Task<HttpResponseMessage> Put(TestNode node, JsonObject body) =>
        await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", body);

    private static async Task<JsonElement> Settings(TestNode node) =>
        await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/node/settings");

    private static async Task<Guid> Submit(TestNode node, string kind = "implement")
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = kind, ["title"] = $"A {kind} job", ["prompt"] = $"Do it {Guid.NewGuid()}",
        });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static void HoldRuns(TestNode node, TaskCompletionSource release) =>
        node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            await release.Task.WaitAsync(ct);
            return (["done"], new AgentRunResult(0, false));
        };

    [Fact]
    public async Task Defaults_are_the_computer_name_one_slot_every_kind_and_each_agent()
    {
        var node = Node();
        var settings = await Settings(node);

        Assert.Equal(Environment.MachineName, settings.GetProperty("name").GetString());
        Assert.Equal(1, settings.GetProperty("slots").GetInt32());
        Assert.True(settings.GetProperty("accepting").GetBoolean());
        Assert.Equal(["spec", "design", "implement", "test", "review", "custom"],
            settings.GetProperty("kinds").EnumerateArray().Select(k => k.GetString()));
        Assert.Empty(settings.GetProperty("labels").EnumerateArray());
        Assert.Contains(settings.GetProperty("agents").EnumerateArray(), a => a.GetProperty("name").GetString() == "claude");
    }

    // L2-024 AC4 (and the rest of the validation): invalid settings are a 400 listing each field, and nothing changes.
    [Theory]
    [InlineData("""{ "slots": 9 }""", "slots")]
    [InlineData("""{ "slots": 0 }""", "slots")]
    [InlineData("""{ "slots": "two" }""", "slots")]
    [InlineData("""{ "name": "" }""", "name")]
    [InlineData("""{ "name": "   " }""", "name")]
    [InlineData("""{ "kinds": ["deploy"] }""", "kinds[0]")]
    [InlineData("""{ "labels": ["Bad Label"] }""", "labels[0]")]
    [InlineData("""{ "agents": [{ "name": "claude", "timeoutSeconds": 30 }] }""", "agents[0].timeoutSeconds")]
    [InlineData("""{ "agents": [{ "name": "nope" }] }""", "agents[0].name")]
    [InlineData("""{ "slots": 2, "agentPriority": ["codex"] }""", "agentPriority")]
    [InlineData("""{ "slots": 2, "agentPriority": ["codex","codex","agy","copilot"] }""", "agentPriority")]
    [InlineData("""{ "slots": 2, "agentPriority": ["codex","unknown","agy","copilot"] }""", "agentPriority")]
    [InlineData("""{ "colour": "red" }""", "colour")]
    public async Task Invalid_settings_are_rejected(string body, string field)
    {
        var node = Node();
        var client = await node.CreateSessionClientAsync();
        var response = await client.PutAsync("/api/node/settings", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), $"no error for {field}: {errors}");
        Assert.Equal(1, (await Settings(node)).GetProperty("slots").GetInt32());
    }

    // L2-040: a valid change is kept, returned in full, and survives a restart; the name is the node's name.
    [Fact]
    public async Task Settings_are_saved_and_survive_a_restart()
    {
        var data = TestNode.NewDataDirectory();
        var node = Node(data: data);
        (await Put(node, new JsonObject
        {
            ["agentPriority"] = new JsonArray("copilot", "agy", "claude", "codex"),
        })).EnsureSuccessStatusCode();
        var response = await Put(node, new JsonObject
        {
            ["name"] = "  Ada's Mac mini  ", ["slots"] = 3, ["kinds"] = new JsonArray("review", "test"), ["labels"] = new JsonArray("gpu", "fast-disk"),
            ["agents"] = new JsonArray(new JsonObject { ["name"] = "claude", ["defaultModel"] = "opus", ["timeoutSeconds"] = 600 }),
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Ada's Mac mini", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());
        Assert.Equal("Ada's Mac mini", (await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/node")).GetProperty("name").GetString());
        await node.DisposeAsync();
        _nodes.Remove(node);

        var restarted = Node(data: data);
        var settings = await Settings(restarted);
        Assert.Equal("Ada's Mac mini", settings.GetProperty("name").GetString());
        Assert.Equal(3, settings.GetProperty("slots").GetInt32());
        Assert.Equal(["test", "review"], settings.GetProperty("kinds").EnumerateArray().Select(k => k.GetString()));
        Assert.Equal(["gpu", "fast-disk"], settings.GetProperty("labels").EnumerateArray().Select(k => k.GetString()));
        Assert.Equal(["copilot", "agy", "claude", "codex"], settings.GetProperty("agentPriority").EnumerateArray().Select(a => a.GetString()));
        Assert.Equal("copilot", settings.GetProperty("agents")[0].GetProperty("name").GetString());
        var claude = settings.GetProperty("agents").EnumerateArray().Single(a => a.GetProperty("name").GetString() == "claude");
        Assert.Equal("opus", claude.GetProperty("defaultModel").GetString());
        Assert.Equal(600, claude.GetProperty("timeoutSeconds").GetInt32());
    }

    // L2-024 AC1: pausing keeps the running job, the next Announce says accepting: false, and no new job is claimed.
    [Fact]
    public async Task Pausing_keeps_the_running_job_and_claims_nothing_new()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        HoldRuns(a, release);
        await a.InstallFakeAgentAsync();
        await Put(a, new JsonObject { ["accepting"] = true }); // the owner's consent (L2-049)
        var running = await Submit(a);
        await TestNode.Eventually(() => Job(a, running).Status == JobStatus.Running, _time);

        Assert.Equal(HttpStatusCode.OK, (await Put(a, new JsonObject { ["accepting"] = false })).StatusCode);
        await Advance(TimeSpan.FromSeconds(3));
        Assert.False((await PeerOf(b, a)).GetProperty("accepting").GetBoolean());

        release.SetResult();
        await TestNode.Eventually(() => Job(a, running).Status == JobStatus.Succeeded);
        var next = await Submit(a);
        await Task.Delay(1500);
        Assert.Equal(JobStatus.Queued, Job(a, next).Status);

        await Put(a, new JsonObject { ["accepting"] = true });
        await TestNode.Eventually(() => Job(a, next).Status == JobStatus.Succeeded, _time);
    }

    // L2-024 AC2 (on this node; across the mesh in slice 050): with 2 slots, at most 2 jobs run at once.
    [Fact]
    public async Task Two_slots_run_at_most_two_jobs()
    {
        var node = Node();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        HoldRuns(node, release);
        await node.InstallFakeAgentAsync();
        await Put(node, new JsonObject { ["slots"] = 2 });
        var jobs = new[] { await Submit(node), await Submit(node), await Submit(node) };

        await TestNode.Eventually(() => jobs.Count(j => Job(node, j).Status == JobStatus.Running) == 2);
        await Task.Delay(500);
        Assert.Equal(2, jobs.Count(j => Job(node, j).Status == JobStatus.Running));
        Assert.Equal(2, node.Services.GetRequiredService<JobWorker>().Slots);
        release.SetResult();
        await TestNode.Eventually(() => jobs.All(j => Job(node, j).Status == JobStatus.Succeeded));
    }

    // L2-024 AC3 (on this node; across the mesh in slice 050): a node that accepts only review does not claim implement.
    [Fact]
    public async Task Only_accepted_kinds_are_claimed()
    {
        var node = Node();
        await node.InstallFakeAgentAsync();
        await Put(node, new JsonObject { ["kinds"] = new JsonArray("review") });

        var implement = await Submit(node, "implement");
        var review = await Submit(node, "review");

        await TestNode.Eventually(() => Job(node, review).Status == JobStatus.Succeeded);
        Assert.Equal(JobStatus.Queued, Job(node, implement).Status);
    }

    // L2-022 AC3: a label the owner adds is in the next Announce as label:<name>, with the generated capabilities.
    [Fact]
    public async Task Labels_and_generated_capabilities_are_announced()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await a.InstallFakeAgentAsync();
        var bin = Directory.CreateTempSubdirectory("tutti-tools-").FullName;
        File.WriteAllText(Path.Combine(bin, OperatingSystem.IsWindows() ? "git.exe" : "git"), "");
        var env = a.Services.GetRequiredService<FakeEnvironment>();
        env.Variables["PATH"] = env.Variables["PATH"] + Path.PathSeparator + bin;

        await Put(a, new JsonObject { ["labels"] = new JsonArray("gpu") });
        await Advance(TimeSpan.FromSeconds(3));

        var capabilities = (await PeerOf(b, a)).GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()).ToList();
        var os = OperatingSystem.IsWindows() ? "os:windows" : OperatingSystem.IsMacOS() ? "os:macos" : "os:linux";
        Assert.Contains(os, capabilities);
        Assert.Contains("agent:claude", capabilities);
        Assert.Contains("tool:git", capabilities);
        Assert.DoesNotContain("tool:dotnet", capabilities);
        Assert.Contains("label:gpu", capabilities);
        var settings = await Settings(a);
        Assert.Contains("label:gpu", settings.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()));
    }

    // L2-040 AC1: peers show the new computer name within 3 s of saving it.
    [Fact]
    public async Task A_new_name_reaches_peers_within_three_seconds()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await Advance(TimeSpan.FromSeconds(3));
        Assert.NotEqual("Render box", (await PeerOf(b, a)).GetProperty("name").GetString());

        var saved = await Put(a, new JsonObject { ["name"] = "Render box" });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        await Advance(TimeSpan.FromSeconds(3));

        Assert.Equal("Render box", (await PeerOf(b, a)).GetProperty("name").GetString());
    }
}
