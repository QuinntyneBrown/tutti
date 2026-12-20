// Traces to: L2-069 (AC1-AC6; AC7's page is in the app's job-detail spec and e2e), L2-022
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
using Tutti.Node.Settings;
using Tutti.Node.Jobs;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>When no computer can take a job, the answer, the job and its row say why (L2-069), on one computer.</summary>
public sealed class WaitingReasonTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    internal static readonly string OtherOs = NodeCapabilities.OperatingSystemCapability == "os:linux" ? "os:windows" : "os:linux";

    public ValueTask DisposeAsync() => _node.DisposeAsync();

    internal static JsonObject Draft(string kind = "implement", params string[] capabilities)
    {
        var draft = new JsonObject { ["kind"] = kind, ["title"] = "Wait", ["prompt"] = $"Do it {Guid.NewGuid()}" };
        if (capabilities.Length > 0) draft["requiredCapabilities"] = new JsonArray([.. capabilities.Select(c => (JsonNode)c)]);
        return draft;
    }

    internal static async Task<JsonElement> SubmitAsync(TestNode node, JsonObject draft)
    {
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", draft);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    internal static async Task SetAsync(TestNode node, JsonObject settings) =>
        (await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", settings)).EnsureSuccessStatusCode();

    internal static async Task<JsonElement> GetAsync(TestNode node, Guid id) =>
        await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");

    internal static string? Reason(JsonElement body) =>
        body.TryGetProperty("waiting", out var w) ? w.GetProperty("reason").GetString() : null;

    internal static string Message(JsonElement body) => body.GetProperty("waiting").GetProperty("message").GetString()!;

    // L2-069 AC1: nobody accepting: the answer says so, and the job is Queued.
    [Fact]
    public async Task With_accepting_off_everywhere_the_answer_says_none_is_accepting()
    {
        await _node.InstallFakeAgentAsync();
        await SetAsync(_node, new JsonObject { ["accepting"] = false });

        var body = await SubmitAsync(_node, Draft());

        Assert.Equal("Queued", body.GetProperty("status").GetString());
        Assert.Equal("no-computer-accepting", Reason(body));
        Assert.Equal("No computer can take this job. None is accepting jobs. It stays queued until an owner turns on Accept jobs, or you cancel it.",
            Message(body));
        var id = body.GetProperty("jobId").GetGuid();
        var job = await GetAsync(_node, id);
        Assert.Equal("Queued", job.GetProperty("status").GetString());
        Assert.Equal("no-computer-accepting", Reason(job));
    }

    // L2-069 AC2: the missing capabilities are named; the job's row carries the reason too.
    [Fact]
    public async Task A_missing_capability_is_named()
    {
        await _node.InstallFakeAgentAsync();

        var body = await SubmitAsync(_node, Draft("test", OtherOs));

        Assert.Equal("missing-capabilities", Reason(body));
        Assert.Equal($"No computer can take this job. None has {OtherOs}. It stays queued until a computer with {OtherOs} is online, or you cancel it.",
            Message(body));
        Assert.Equal([OtherOs], body.GetProperty("waiting").GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()));
        var page = await (await _node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/jobs");
        var row = page.GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetGuid() == body.GetProperty("jobId").GetGuid());
        Assert.Equal("missing-capabilities", Reason(row));
    }

    // L2-069: several missing capabilities read as a list.
    [Fact]
    public async Task Several_missing_capabilities_are_listed()
    {
        await _node.InstallFakeAgentAsync();

        var body = await SubmitAsync(_node, Draft("test", OtherOs, "label:gpu", "tool:xcode"));

        Assert.StartsWith($"No computer can take this job. None has {OtherOs}, label:gpu and tool:xcode. ", Message(body));
    }

    // L2-069 AC3 on this computer: it accepts only review jobs.
    [Fact]
    public async Task A_kind_no_computer_accepts_is_named()
    {
        await _node.InstallFakeAgentAsync();
        await SetAsync(_node, new JsonObject { ["kinds"] = new JsonArray("review") });

        var body = await SubmitAsync(_node, Draft("implement"));

        Assert.Equal("kind-not-accepted", Reason(body));
        Assert.Equal("No computer can take this job. None accepts implement jobs. It stays queued until one does, or you cancel it.", Message(body));
    }

    // L2-069: a computer with no working agent cannot take it.
    [Fact]
    public async Task Without_a_working_agent_the_answer_says_so()
    {
        var body = await SubmitAsync(_node, Draft());

        Assert.Equal("no-agent", Reason(body));
        Assert.Equal("No computer can take this job. None has a working agent. It stays queued until one does, or you cancel it.", Message(body));
    }

    // L2-069: the reasons are checked in order: accepting comes before kinds and capabilities.
    [Fact]
    public async Task The_first_reason_that_applies_is_given()
    {
        await SetAsync(_node, new JsonObject { ["accepting"] = false, ["kinds"] = new JsonArray("review") });

        var body = await SubmitAsync(_node, Draft("implement", OtherOs));

        Assert.Equal("no-computer-accepting", Reason(body));
    }

    // L2-069 AC4: the only slot is in use: all busy; once the job is claimed it has no waiting.
    [Fact]
    public async Task With_every_slot_in_use_the_job_waits_for_a_free_one()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runner = _node.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = async (_, ct) =>
        {
            await release.Task.WaitAsync(ct);
            return (["done"], new AgentRunResult(0, false));
        };
        await _node.InstallFakeAgentAsync();
        await SetAsync(_node, new JsonObject { ["slots"] = 1 });
        var first = (await SubmitAsync(_node, Draft())).GetProperty("jobId").GetGuid();
        var store = _node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(first)?.Status == JobStatus.Running);

        var body = await SubmitAsync(_node, Draft());
        var second = body.GetProperty("jobId").GetGuid();

        Assert.Equal("all-busy", Reason(body));
        Assert.Equal("Every computer that can run this job is busy. It starts when one is free.", Message(body));
        runner.Script = (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["done"], new AgentRunResult(0, false)));
        release.SetResult();
        await TestNode.Eventually(() => store.GetJob(second)?.Status is JobStatus.Running or JobStatus.Succeeded);
        Assert.Null(Reason(await GetAsync(_node, second)));
    }

    // L2-069 AC5: an idle computer that can take the job: no waiting.
    [Fact]
    public async Task An_idle_computer_that_can_take_it_means_no_waiting()
    {
        await _node.InstallFakeAgentAsync();

        var body = await SubmitAsync(_node, Draft());

        Assert.False(body.TryGetProperty("waiting", out _));
    }

    // L2-069: a job that waits on other jobs is Blocked, not waiting for a computer.
    [Fact]
    public async Task A_finished_or_blocked_job_has_no_waiting()
    {
        await SetAsync(_node, new JsonObject { ["accepting"] = false });
        var first = (await SubmitAsync(_node, Draft())).GetProperty("jobId").GetGuid();
        var blocked = Draft();
        blocked["dependsOn"] = new JsonArray(first.ToString());

        var body = await SubmitAsync(_node, blocked);

        Assert.Equal("Blocked", body.GetProperty("status").GetString());
        Assert.False(body.TryGetProperty("waiting", out _));
    }

    // L2-069 AC6 on this computer: turning Accept jobs on changes the reason at once.
    [Fact]
    public async Task Turning_accepting_on_clears_that_reason()
    {
        await _node.InstallFakeAgentAsync();
        await SetAsync(_node, new JsonObject { ["accepting"] = false, ["kinds"] = new JsonArray("review") });
        var id = (await SubmitAsync(_node, Draft("implement"))).GetProperty("jobId").GetGuid();

        await SetAsync(_node, new JsonObject { ["accepting"] = true });

        Assert.Equal("kind-not-accepted", Reason(await GetAsync(_node, id)));
    }
}

/// <summary>L2-069 across the factory: each peer's accepting, kinds, capabilities and slots count.</summary>
public sealed class WaitingReasonFactoryTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public WaitingReasonFactoryTests() => _network = new SimulatedNetwork(_time, seed: 69);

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

    private async Task Drive(Func<Task<bool>> condition, int stepMs = 20, int maxMs = 30_000)
    {
        for (var moved = 0; !await condition(); moved += stepMs)
        {
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
    }

    private Task Drive(Func<bool> condition) => Drive(() => Task.FromResult(condition()));

    private async Task<(TestNode A, TestNode B)> PairAsync()
    {
        var a = Node("a");
        var b = Node("b");
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));
        return (a, b);
    }

    private static Peer PeerOf(TestNode node) => node.Services.GetRequiredService<PeerTable>().Snapshot().Single();

    // L2-069 AC1 in a factory: members take no work until their owners turn accepting on.
    [Fact]
    public async Task With_no_member_accepting_the_answer_says_none_is_accepting()
    {
        var (a, b) = await PairAsync();
        await a.InstallFakeAgentAsync();
        await b.InstallFakeAgentAsync();

        var body = await WaitingReasonTests.SubmitAsync(a, WaitingReasonTests.Draft());

        Assert.Equal("no-computer-accepting", WaitingReasonTests.Reason(body));
    }

    // L2-069 AC3: the only accepting computer is a peer that accepts only review jobs; the Announce says so.
    [Fact]
    public async Task A_peer_that_accepts_only_review_jobs_cannot_take_an_implement_job()
    {
        var (a, b) = await PairAsync();
        await b.InstallFakeAgentAsync();
        await WaitingReasonTests.SetAsync(b, new JsonObject { ["accepting"] = true, ["kinds"] = new JsonArray("review") });
        await Drive(() => PeerOf(a) is { Accepting: true, Kinds: [JobKind.Review] });

        var body = await WaitingReasonTests.SubmitAsync(a, WaitingReasonTests.Draft("implement"));

        Assert.Equal("kind-not-accepted", WaitingReasonTests.Reason(body));
        Assert.Null(WaitingReasonTests.Reason(await WaitingReasonTests.SubmitAsync(a, WaitingReasonTests.Draft("review"))));
    }

    // L2-069 AC2 in a factory: the message names the factory a computer with the capability must join.
    [Fact]
    public async Task The_message_names_the_factory_to_join()
    {
        var (a, b) = await PairAsync();
        await b.InstallFakeAgentAsync();
        await WaitingReasonTests.SetAsync(b, new JsonObject { ["accepting"] = true });
        await Drive(() => PeerOf(a).Accepting);

        var body = await WaitingReasonTests.SubmitAsync(a, WaitingReasonTests.Draft("test", "tool:xcode"));

        Assert.Equal("No computer can take this job. None has tool:xcode. It stays queued until a computer with tool:xcode joins Studio, or you cancel it.",
            WaitingReasonTests.Message(body));
    }

    // L2-069 AC6: an owner turns Accept jobs on elsewhere; within 3 s the job no longer gives that reason.
    [Fact]
    public async Task A_peer_turning_accepting_on_clears_the_reason_within_3_s()
    {
        var (a, b) = await PairAsync();
        await b.InstallFakeAgentAsync();
        b.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ([], new AgentRunResult(-1, false));
        };
        var id = (await WaitingReasonTests.SubmitAsync(a, WaitingReasonTests.Draft())).GetProperty("jobId").GetGuid();
        Assert.Equal("no-computer-accepting", WaitingReasonTests.Reason(await WaitingReasonTests.GetAsync(a, id)));

        await WaitingReasonTests.SetAsync(b, new JsonObject { ["accepting"] = true });
        var turned = _time.GetUtcNow();

        await Drive(async () => WaitingReasonTests.Reason(await WaitingReasonTests.GetAsync(a, id)) != "no-computer-accepting");
        Assert.True(_time.GetUtcNow() - turned <= TimeSpan.FromSeconds(3), $"took {(_time.GetUtcNow() - turned).TotalMilliseconds} ms");
    }
}

/// <summary>L2-069: Announce carries the accepted kinds after the digest, so nodes on either side of the change still read each other.</summary>
public sealed class AnnounceKindsTests
{
    private static Tutti.Node.Mesh.Announce Announce(IReadOnlyList<string>? kinds) =>
        new("Mac", 1, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 7400), ["agent:claude"], 2, 1, true, [Guid.NewGuid()],
            [new Tutti.Node.Mesh.DigestEntry(Guid.NewGuid(), 5)], kinds);

    [Fact]
    public void The_kinds_survive_the_wire()
    {
        var sent = Announce(["review", "test"]);
        var read = (Tutti.Node.Mesh.Announce)Tutti.Node.Mesh.MessageBodies.Read(sent.Type, Tutti.Node.Mesh.MessageBodies.Write(sent))!;
        Assert.Equal(["review", "test"], read.Kinds);
        Assert.Equal(sent, read);
    }

    [Fact]
    public void An_announce_from_a_node_without_kinds_reads_as_all_kinds()
    {
        var sent = Announce(null);
        var read = (Tutti.Node.Mesh.Announce)Tutti.Node.Mesh.MessageBodies.Read(sent.Type, Tutti.Node.Mesh.MessageBodies.Write(sent))!;
        Assert.Null(read.Kinds);
        Assert.Equal(sent.Digest, read.Digest);
    }
}
