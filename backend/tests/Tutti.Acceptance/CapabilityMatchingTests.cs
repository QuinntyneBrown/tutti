// Traces to: L2-022 (AC1 on this node, AC2)
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Settings;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class CapabilityMatchingTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));
    private static readonly string ThisOs = NodeCapabilities.OperatingSystemCapability;
    private static readonly string OtherOs = ThisOs == "os:linux" ? "os:windows" : "os:linux";

    public CapabilityMatchingTests() => _network = new SimulatedNetwork(_time, seed: 49);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name = "a", FactoryMembership? factory = null)
    {
        var node = new TestNode().OnNetwork(_network, _time, name);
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

    private static async Task<Guid> Submit(TestNode node, JsonArray? capabilities = null, bool repository = false)
    {
        var draft = new JsonObject { ["kind"] = "implement", ["title"] = "Match", ["prompt"] = $"Do it {Guid.NewGuid()}" };
        if (capabilities is not null) draft["requiredCapabilities"] = capabilities;
        if (repository) draft["repository"] = new JsonObject { ["url"] = "https://github.com/acme/ledger.git", ["ref"] = "main" };
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", draft);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static async Task<string[]?> MissingOf(TestNode node, Guid id)
    {
        var page = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/jobs");
        var item = page.GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetGuid() == id);
        return item.TryGetProperty("missingCapabilities", out var m) ? m.EnumerateArray().Select(c => c.GetString()!).ToArray() : null;
    }

    // L2-022 AC1 (this node; claim intents across the mesh come with slice 050): only a node with every required capability takes the job.
    [Fact]
    public async Task A_node_takes_only_jobs_whose_capabilities_it_has()
    {
        var node = Node();
        await node.InstallFakeAgentAsync();

        var elsewhere = await Submit(node, [OtherOs]);
        var here = await Submit(node, [ThisOs, "agent:claude"]);

        await TestNode.Eventually(() => Job(node, here).Status == JobStatus.Succeeded);
        Assert.Equal(JobStatus.Queued, Job(node, elsewhere).Status);
    }

    // L2-022: a job that names a repository needs git.
    [Fact]
    public async Task A_job_with_a_repository_needs_git()
    {
        var node = Node();
        await node.InstallFakeAgentAsync(withGit: false);

        var id = await Submit(node, repository: true);
        await Task.Delay(1500);

        Assert.Equal(JobStatus.Queued, Job(node, id).Status);
        Assert.Equal(["tool:git"], await MissingOf(node, id));
    }

    // L2-022 AC2: a job no online node can run says which capabilities are missing, and stays Queued.
    [Fact]
    public async Task A_job_no_online_node_can_run_lists_the_missing_capabilities()
    {
        var node = Node();
        await node.InstallFakeAgentAsync();
        var runnable = await Submit(node);
        var stuck = await Submit(node, [OtherOs, "label:gpu"]);

        await TestNode.Eventually(() => Job(node, runnable).Status == JobStatus.Succeeded);
        Assert.Null(await MissingOf(node, runnable));
        Assert.Equal([OtherOs, "label:gpu"], await MissingOf(node, stuck));
        Assert.Equal(JobStatus.Queued, Job(node, stuck).Status);
    }

    // L2-022 AC2: an online peer that has the capabilities makes the job runnable, so the warning goes.
    [Fact]
    public async Task An_online_peer_with_the_capabilities_clears_the_warning()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["labels"] = new JsonArray("gpu") });
        var id = await Submit(a, ["label:gpu"]);
        Assert.Equal(["label:gpu"], await MissingOf(a, id));

        await Advance(TimeSpan.FromSeconds(3));

        Assert.Null(await MissingOf(a, id));
    }

    // L2-037 AC4 needs this computer's own capabilities in the UI.
    [Fact]
    public async Task The_node_lists_its_own_capabilities()
    {
        var node = Node();
        await node.InstallFakeAgentAsync();
        var info = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/node");
        var caps = info.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()).ToList();
        Assert.Contains(ThisOs, caps);
        Assert.Contains("agent:claude", caps);
        Assert.Contains("tool:git", caps);
    }
}
