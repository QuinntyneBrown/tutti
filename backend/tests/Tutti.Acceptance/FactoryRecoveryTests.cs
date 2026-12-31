// Traces to: L2-101 through L2-112, L2-352. Real owner HTTP routes, fake processes and private ledger.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class FactoryRecoveryTests
{
    private static TestNode Studio() => new TestNode().JoinFactory(new FactoryMembership(Guid.NewGuid(), "Private Studio", new byte[32]));

    [Fact]
    public async Task Owner_observes_unknown_paths_without_doing_work()
    {
        await using var node = Studio();
        var client = await node.CreateSessionClientAsync();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var before = ledger.CountEvents();
        var body = await client.GetFromJsonAsync<JsonObject>("/api/diagnostics");
        Assert.Equal("unknown", body!["discovery"]!.GetValue<string>());
        Assert.Single(body["computers"]!.AsArray());
        Assert.Empty(body["sync"]!.AsArray());
        Assert.Equal(before, ledger.CountEvents());
        Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync("/api/diagnostics")).StatusCode);
    }

    [Fact]
    public async Task Recovery_is_bounded_and_export_is_redacted()
    {
        await using var node = Studio();
        var client = await node.CreateSessionClientAsync();
        var check = await client.PostAsJsonAsync("/api/diagnostics/recheck", new { });
        check.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/diagnostics/recheck", new { })).StatusCode);
        var audit = await client.GetStringAsync("/api/diagnostics/export");
        Assert.Contains("recheck", audit);
        Assert.DoesNotContain("Private Studio", audit);
        Assert.DoesNotContain(node.DataDirectory, audit);
    }

    // L2-352 AC1–2
    [Fact]
    public async Task Only_allowed_profiles_are_probed_and_sign_out_blocks_codex()
    {
        await using var node = new TestNode().WithSetting("Tutti:AllowedAgents", "codex");
        var dir = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "native cli")).FullName;
        var bin = Path.Combine(dir, "codex.exe");
        File.WriteAllText(bin, "");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["TUTTI_AGENT_CODEX_BIN"] = bin;
        var proc = node.Services.GetRequiredService<FakeProcessRunner>();
        proc.Script = (spec, _) => Task.FromResult(spec.Arguments.Contains("login") ? FakeProcessRunner.Exit(1, "Not logged in") : FakeProcessRunner.Exit(0, "codex-cli 1"));
        var registry = node.Services.GetRequiredService<AgentRegistry>();
        var status = Assert.Single(await registry.ProbeAllAsync(default));
        Assert.Equal("signed-out", status.Reason);
        Assert.True(status.ExecutableFound);
        Assert.Equal("signed-out", status.Readiness);
        Assert.Empty(registry.Capabilities);
        proc.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(0, "Logged in"));
        var recovered = Assert.Single(await registry.ProbeAllAsync(default));
        Assert.Equal("ready", recovered.Readiness);
        Assert.Equal("codex", recovered.SetupProvider);
        Assert.Equal(["agent:codex"], registry.Capabilities);
    }

    [Theory]
    [InlineData(true, "arm64", "aarch64")]
    [InlineData(false, "x64", "x86_64")]
    public void Native_windows_paths_support_both_npm_layouts(bool arm, string arch, string target)
    {
        var paths = AgentResolver.CodexFolders("Program Files", arm).ToArray();
        Assert.Contains(Path.Combine("Program Files", "node_modules", "@openai", "codex", "node_modules", "@openai", "codex-win32-" + arch, "vendor", target + "-pc-windows-msvc", "codex"), paths);
        Assert.Contains(Path.Combine("Program Files", "node_modules", "@openai", "codex-win32-" + arch, "vendor", target + "-pc-windows-msvc", "codex"), paths);
        Assert.True(AgentResolver.DifferentWindowsAccount(@"C:\Users\worker", @"C:\Users\someone else\bin\codex.exe"));
        Assert.False(AgentResolver.DifferentWindowsAccount(@"C:\Users\worker", @"C:\Program Files\codex.exe"));
    }

    [Fact]
    public async Task File_policy_survives_restart_and_login_timeout_never_leaks()
    {
        var data = TestNode.NewDataDirectory();
        File.WriteAllText(Path.Combine(data, "allowed-agents.txt"), "codex\n");
        for (int i = 0; i < 2; i++)
        {
            await using var node = TestNode.WithData(data);
            var cli = Path.Combine(data, "codex.exe");
            File.WriteAllText(cli, "");
            node.Services.GetRequiredService<FakeEnvironment>().Variables["TUTTI_AGENT_CODEX_BIN"] = cli;
            var proc = node.Services.GetRequiredService<FakeProcessRunner>();
            proc.Script = (spec, _) => Task.FromResult(spec.Arguments.Contains("login")
                ? FakeProcessRunner.TimedOut("https://private.invalid/secret") : FakeProcessRunner.Exit(0, "codex-cli 1"));
            var registry = node.Services.GetRequiredService<AgentRegistry>();
            var status = Assert.Single(await registry.ProbeAllAsync(default));
            Assert.Equal("probe-timeout", status.Reason);
            Assert.Empty(registry.Capabilities);
            using var client = await node.CreateSessionClientAsync();
            Assert.DoesNotContain("private.invalid", await client.GetStringAsync("/api/diagnostics/export"));
        }
    }

    [Fact]
    public async Task Required_agent_survives_workflow_submission()
    {
        await using var node = Studio();
        var client = await node.CreateSessionClientAsync();
        var definition = new { title = "Check", requiredAgent = "codex", cards = new[] { new { id = 1, x = 0, y = 0, title = "Review", prompt = "Read", after = Array.Empty<int>() } } };
        var response = await client.PostAsJsonAsync("/api/workflows", new { id = Guid.NewGuid(), definition });
        response.EnsureSuccessStatusCode();
        var run = await response.Content.ReadFromJsonAsync<JsonObject>();
        var job = node.Services.GetRequiredService<LedgerStore>().GetJob(run!["jobs"]![0]!["jobId"]!.GetValue<Guid>());
        Assert.Contains("agent:codex", job!.Draft.RequiredCapabilities);
    }
}

// L2-108, L2-111, L2-112
public class VerificationTests
{
    [Fact]
    public async Task Preview_is_read_only_and_unknown_targets_are_rejected()
    {
        await using var node = new TestNode().JoinFactory(new(Guid.NewGuid(), "Studio", new byte[32]));
        var client = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var count = store.CountEvents();
        var preview = await client.PostAsJsonAsync("/api/diagnostics/preview", new
        {
            title = "Task",
            requiredAgent = "codex",
            cards = new[] { new { id = 1, title = "Test", prompt = "Check", x = 0, y = 0, after = Array.Empty<int>() } }
        });
        preview.EnsureSuccessStatusCode();
        Assert.Contains("paused", await preview.Content.ReadAsStringAsync());
        var verify = await client.PostAsJsonAsync("/api/diagnostics/verify", new { nodes = new[] { Guid.NewGuid() }, agent = "codex" });
        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
        Assert.Equal(count, store.CountEvents());
    }

    [Fact]
    public async Task Setup_then_four_tasks_then_join_does_not_reserve_slots_or_create_jobs()
    {
        await using var node = new TestNode().JoinFactory(new(Guid.NewGuid(), "Studio", new byte[32]));
        using var client = await node.CreateSessionClientAsync();
        await node.InstallFakeAgentAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 2 })).EnsureSuccessStatusCode();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var before = store.CountEvents();
        var cards = Enumerable.Range(1, 6).Select(id => new
        {
            id, title = "Step " + id, prompt = "Review", x = 0, y = 0,
            repository = id == 1 ? new { url = "https://example.com/team/repo.git" } : null,
            after = id == 1 ? Array.Empty<int>() : id == 6 ? [2, 3, 4, 5] : [1]
        });
        var check = await client.PostAsJsonAsync("/api/diagnostics/preview", new { title = "Preview", cards });
        check.EnsureSuccessStatusCode();
        var result = await check.Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal(1, result!["now"]!.GetValue<int>());
        Assert.Equal(5, result["dependent"]!.GetValue<int>());
        Assert.Equal(5, result["eligibleLater"]!.GetValue<int>());
        Assert.Equal("repository-unverified", result["cards"]![0]!["access"]!.GetValue<string>());
        Assert.Equal(before, store.CountEvents());
    }

    [Theory]
    [InlineData(0, "zero")]
    [InlineData(0, "missing")]
    [InlineData(0, "partial")]
    [InlineData(1, "failure")]
    [InlineData(0, "stale")]
    [InlineData(-1073741502, "error")]
    [InlineData(0, "pass")]
    public async Task Verification_checks_the_runner_and_current_attempt(int exit, string mode)
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var dir = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "bin")).FullName;
        var env = node.Services.GetRequiredService<FakeEnvironment>();
        env.Variables["PATH"] = dir;
        foreach (var name in new[] { "node", "codex" }) File.WriteAllText(Path.Combine(dir, name + (OperatingSystem.IsWindows() ? ".exe" : "")), "");
        var proc = node.Services.GetRequiredService<FakeProcessRunner>();
        proc.Script = (spec, _) => Task.FromResult(spec.Arguments.Contains("-e")
            ? FakeProcessRunner.Exit(exit, $"fixture-v1:{(mode == "stale" ? "old" : spec.Arguments.Last())}:{(mode == "zero" ? 0 : mode == "partial" ? 2 : 3)}:3")
            : FakeProcessRunner.Exit(0, "Logged in"));
        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(default);
        node.JoinFactory(new(Guid.NewGuid(), "Studio", new byte[32]));
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (req, _) =>
        {
            if (mode != "missing") File.WriteAllText(Path.Combine(req.WorkingDirectory, ".tutti-output"), "TUTTI_OK\nReviewed fixture");
            return Task.FromResult<(IReadOnlyList<string>, Tutti.Node.Seams.AgentRunResult)>(([], new(0, false)));
        };
        var local = node.Services.GetRequiredService<LocalLedger>().NodeId;
        var resp = await client.PostAsJsonAsync("/api/diagnostics/verify", new { nodes = new[] { local }, agent = "codex" });
        resp.EnsureSuccessStatusCode();
        var id = (await resp.Content.ReadFromJsonAsync<JsonArray>())![0]!["jobId"]!.GetValue<Guid>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal());
        var job = store.GetJob(id)!;
        Assert.Equal(local, job.Node);
        Assert.Equal(mode == "pass" ? JobStatus.Succeeded : JobStatus.Failed, job.Status);
        Assert.Contains("verify:" + local.ToString("N"), job.Draft.RequiredCapabilities);
    }
}
