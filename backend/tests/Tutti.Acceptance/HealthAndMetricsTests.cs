// Traces to: L2-054 (AC1, AC2, AC4), L2-028 (AC10)
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class HealthAndMetricsTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public HealthAndMetricsTests() => _network = new SimulatedNetwork(_time, seed: 77);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name, FactoryMembership? factory = null)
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

    private static async Task<(HttpStatusCode Code, JsonElement Body)> Health(TestNode node)
    {
        var response = await node.CreateClient().GetAsync("/api/health");
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static async Task<string> Metrics(TestNode node)
    {
        var response = await node.CreateClient().GetAsync("/api/metrics");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>The value of one sample line, e.g. <c>jobs{status="queued"}</c>; null when absent.</summary>
    private static double? Sample(string text, string series)
    {
        var line = text.Split('\n').FirstOrDefault(l => l.StartsWith(series + " ", StringComparison.Ordinal));
        return line is null ? null : double.Parse(line[(series.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture);
    }

    // L2-054 AC1: no agent installed makes agents unhealthy, and the node degraded, not unhealthy.
    [Fact]
    public async Task No_agent_means_agents_unhealthy_and_the_node_degraded()
    {
        var node = Node("a");
        var (code, body) = await Health(node);

        Assert.Equal(HttpStatusCode.OK, code);
        Assert.Equal("degraded", body.GetProperty("status").GetString());
        Assert.Equal("healthy", body.GetProperty("storage").GetProperty("status").GetString());
        var agents = body.GetProperty("agents");
        Assert.Equal("unhealthy", agents.GetProperty("status").GetString());
        var claude = agents.GetProperty("profiles").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "claude");
        Assert.False(claude.GetProperty("installed").GetBoolean());
    }

    // L2-028 AC14, L2-054 AC4: a launcher alone does not install Copilot.
    [Theory]
    [InlineData(127, "not-found", "healthy")]
    [InlineData(1, "probe-failed", "degraded")]
    public async Task Copilot_launcher_distinguishes_a_missing_CLI_from_a_failed_probe(int exit, string reason, string health)
    {
        await using var node = new TestNode();
        var bin = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "copilot-shim")).FullName;
        var launcher = Path.Combine(bin, OperatingSystem.IsWindows() ? "copilot.exe" : "copilot");
        File.WriteAllText(launcher, "");
        File.WriteAllText(Path.Combine(bin, OperatingSystem.IsWindows() ? "agy.exe" : "agy"), "");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(FakeProcessRunner.Exit(spec.FileName == launcher ? exit : 0, "version"));
        var registry = node.Services.GetRequiredService<Tutti.Node.Agents.AgentRegistry>();
        await registry.ProbeAllAsync(CancellationToken.None);
        Assert.Equal(reason, registry.StatusOf("copilot")?.Reason);
        Assert.Equal(["agent:agy"], registry.Capabilities);
        var (_, body) = await Health(node);
        Assert.Equal(health, body.GetProperty("agents").GetProperty("status").GetString());
    }

    // L2-054 AC4: an absent built-in is optional unless explicitly configured.
    [Theory]
    [InlineData(false, "healthy")]
    [InlineData(true, "degraded")]
    public async Task Codex_only_health_reflects_whether_Claude_was_configured(bool configured, string expected)
    {
        await using var node = new TestNode();
        if (configured) node.WithSetting("Tutti:Agents:claude:Path", Path.Combine(node.DataDirectory, "missing"));
        var path = Path.Combine(node.DataDirectory, OperatingSystem.IsWindows() ? "codex.exe" : "codex");
        File.WriteAllText(path, "");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["TUTTI_AGENT_CODEX_BIN"] = path;
        await node.Services.GetRequiredService<Tutti.Node.Agents.AgentRegistry>().ProbeAllAsync(CancellationToken.None);

        var (_, body) = await Health(node);
        Assert.Equal(expected, body.GetProperty("agents").GetProperty("status").GetString());
    }

    // L2-054: with an agent, storage and a mesh with a peer online, every part is healthy.
    [Fact]
    public async Task A_member_with_an_agent_and_a_peer_is_healthy()
    {
        var a = Node("a", Studio);
        Node("b", Studio);
        await a.InstallFakeAgentAsync();
        await Advance(TimeSpan.FromSeconds(3));

        var (code, body) = await Health(a);

        Assert.Equal(HttpStatusCode.OK, code);
        Assert.Equal("healthy", body.GetProperty("agents").GetProperty("status").GetString());
        var mesh = body.GetProperty("mesh");
        Assert.Equal("healthy", mesh.GetProperty("status").GetString());
        Assert.Equal(1, mesh.GetProperty("onlinePeers").GetInt32());
        Assert.Single(mesh.GetProperty("interfaces").EnumerateArray());
        // L2-036 AC8: the header's sync pill names the multicast group and port.
        var options = a.Services.GetRequiredService<Tutti.Node.Mesh.MeshOptions>();
        Assert.Equal($"{options.Group}:{options.MulticastPort}", mesh.GetProperty("group").GetString());
        Assert.Equal("healthy", body.GetProperty("status").GetString());
    }

    // L2-054 AC2: 3 datagrams with bad tags count as mesh_rejected_total{reason="auth-failed"} 3.
    [Fact]
    public async Task Bad_tags_are_counted_as_auth_failed()
    {
        var a = Node("a", Studio);
        await Advance(TimeSpan.FromSeconds(1));
        var intruder = _network.Join("intruder");
        var foreign = new EnvelopeCodec(MeshKey.Derive(RandomNumberGenerator.GetBytes(32)));
        for (ulong i = 1; i <= 3; i++)
            await intruder.SendMulticastAsync(foreign.Seal(new EnvelopeHeader(Studio.FactoryId, Guid.NewGuid(), i, 0x0193_0000_0000_0001), new Leave()));
        await Advance(TimeSpan.FromSeconds(1));

        var text = await Metrics(a);
        Assert.Equal(3, Sample(text, "mesh_rejected_total{reason=\"auth-failed\"}"));
        Assert.Contains("# TYPE mesh_rejected_total counter", text);
    }

    // L2-054: the mesh, job and claim series, in Prometheus text format.
    [Fact]
    public async Task Metrics_cover_the_mesh_jobs_and_claims()
    {
        var a = Node("a", Studio);
        var b = Node("b", Studio);
        await a.InstallFakeAgentAsync();
        var client = await a.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true });
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "test", ["title"] = "Metrics", ["prompt"] = "Run" });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => a.Services.GetRequiredService<LedgerStore>().GetJob(id)!.Status == JobStatus.Succeeded, _time);
        await Advance(TimeSpan.FromSeconds(3));

        var text = await Metrics(a);
        Assert.True(Sample(text, "mesh_datagrams_sent_total") >= 1);
        Assert.True(Sample(text, "mesh_datagrams_received_total") >= 1);
        Assert.Equal(1, Sample(text, "mesh_peers{status=\"online\"}"));
        Assert.Equal(0, Sample(text, "mesh_peers{status=\"offline\"}"));
        Assert.Equal(1, Sample(text, "jobs{status=\"succeeded\"}"));
        Assert.Equal(0, Sample(text, "jobs{status=\"queued\"}"));
        Assert.Equal(1, Sample(text, "job_duration_seconds_count"));
        Assert.Equal(1, Sample(text, "job_duration_seconds_bucket{le=\"+Inf\"}"));
        Assert.NotNull(Sample(text, "job_duration_seconds_sum"));
        Assert.Equal(0, Sample(text, "job_claim_conflicts_total"));
        Assert.Contains("# TYPE job_duration_seconds histogram", text);
        Assert.Matches(new Regex("^# HELP mesh_peers ", RegexOptions.Multiline), text);
    }
}
