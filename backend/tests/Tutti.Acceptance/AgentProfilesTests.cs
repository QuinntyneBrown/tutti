// Traces to: L2-028, L2-352
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class AgentProfilesTests
{
    private static string ExecutableName => OperatingSystem.IsWindows() ? "claude.exe" : "claude";

    private static string FakeInstall(string? dir = null)
    {
        dir ??= Directory.CreateTempSubdirectory("tutti-bin-").FullName;
        File.WriteAllText(Path.Combine(dir, ExecutableName), "");
        return dir;
    }

    private static async Task<JsonElement> Agent(TestNode node)
    {
        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        var info = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/node");
        return info.GetProperty("agents").EnumerateArray().Single(a => a.GetProperty("name").GetString() == "claude");
    }

    // L2-352 AC1–2. A successful version probe alone cannot verify an account.
    [Theory]
    [InlineData("{\"loggedIn\":true}", 0, "ready", true)]
    [InlineData("{\"loggedIn\":false}", 1, "signed-out", false)]
    [InlineData("{\"loggedIn\":true}", 1, "unknown", true)]
    [InlineData("malformed private output", 0, "unknown", true)]
    [InlineData("{}", 0, "unknown", true)]
    [InlineData("{\"loggedIn\":true,\"loginExpiresAt\":\"2000-01-01T00:00:00Z\"}", 0, "unknown", true)]
    public async Task Guided_setup_reports_evidence_separately_from_eligibility(string output, int exit, string readiness, bool eligible)
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = FakeInstall();
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(spec.Arguments.SequenceEqual(["auth", "status"])
                ? FakeProcessRunner.Exit(exit, output) : FakeProcessRunner.Exit(0, "2.0"));
        var agent = await Agent(node);
        Assert.Equal(readiness, agent.GetProperty("readiness").GetString());
        Assert.True(agent.GetProperty("executableFound").GetBoolean());
        Assert.Equal("claude", agent.GetProperty("setupProvider").GetString());
        Assert.Equal(eligible, agent.GetProperty("installed").GetBoolean());
        Assert.DoesNotContain("private output", agent.GetRawText());
    }

    [Fact]
    public async Task Custom_arguments_do_not_offer_builtin_setup()
    {
        await using var node = new TestNode().WithSetting("Tutti:Agents:claude:Arguments:0", "{prompt}");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = FakeInstall();
        var agent = await Agent(node);
        Assert.False(agent.TryGetProperty("setupProvider", out var provider) && provider.ValueKind == JsonValueKind.String);
        Assert.NotEqual("ready", agent.GetProperty("readiness").GetString());
    }

    // L2-028 AC1: an executable found only on PATH is reported installed, with its absolute path and version.
    [Fact]
    public async Task Executable_on_path_is_installed()
    {
        await using var node = new TestNode();
        var bin = FakeInstall();
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(FakeProcessRunner.Exit(0, "2.1.0 (Claude Code)"));

        var agent = await Agent(node);

        Assert.True(agent.GetProperty("installed").GetBoolean());
        Assert.Equal(Path.Combine(bin, ExecutableName), agent.GetProperty("path").GetString());
        Assert.Equal("2.1.0 (Claude Code)", agent.GetProperty("version").GetString());
        Assert.Collection(node.Services.GetRequiredService<FakeProcessRunner>().Runs,
            run => Assert.Equal(["--version"], run.Arguments),
            run => Assert.Equal(["auth", "status"], run.Arguments));
        Assert.Contains("agent:claude", node.Services.GetRequiredService<AgentRegistry>().Capabilities);
    }

    // L2-028 AC2: a missing executable is not installed and its capability is not advertised.
    [Fact]
    public async Task Missing_executable_is_not_installed()
    {
        await using var node = new TestNode();

        var agent = await Agent(node);

        Assert.False(agent.GetProperty("installed").GetBoolean());
        Assert.Equal("not-found", agent.GetProperty("reason").GetString());
        Assert.DoesNotContain("agent:claude", node.Services.GetRequiredService<AgentRegistry>().Capabilities);
        Assert.Empty(node.Services.GetRequiredService<FakeProcessRunner>().Runs);
    }

    // L2-028 AC3: --version that does not return within 8 s is a probe timeout, and the process is stopped.
    [Fact]
    public async Task Slow_probe_times_out()
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = FakeInstall();
        var runner = node.Services.GetRequiredService<FakeProcessRunner>();
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.TimedOut());

        var agent = await Agent(node);

        Assert.False(agent.GetProperty("installed").GetBoolean());
        Assert.Equal("probe-timeout", agent.GetProperty("reason").GetString());
        Assert.Equal(TimeSpan.FromSeconds(8), Assert.Single(runner.Runs).Timeout);
    }

    [Fact]
    public async Task Configuration_wins_over_environment_variable_and_path()
    {
        var configured = FakeInstall();
        await using var node = new TestNode().WithSetting("Tutti:Agents:claude:Path", Path.Combine(configured, ExecutableName));
        var env = node.Services.GetRequiredService<FakeEnvironment>();
        env.Variables["PATH"] = FakeInstall();
        env.Variables["TUTTI_AGENT_CLAUDE_BIN"] = Path.Combine(FakeInstall(), ExecutableName);

        var agent = await Agent(node);

        Assert.Equal(Path.Combine(configured, ExecutableName), agent.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Environment_variable_wins_over_path()
    {
        await using var node = new TestNode();
        var env = node.Services.GetRequiredService<FakeEnvironment>();
        var fromEnv = Path.Combine(FakeInstall(), ExecutableName);
        env.Variables["PATH"] = FakeInstall();
        env.Variables["TUTTI_AGENT_CLAUDE_BIN"] = fromEnv;

        Assert.Equal(fromEnv, (await Agent(node)).GetProperty("path").GetString());
    }

    // L2-028 AC4: each placeholder is exactly one argument, so shell syntax stays literal.
    [Fact]
    public void Placeholders_become_single_literal_arguments()
    {
        var profile = new AgentProfile("claude", ["-p", "{prompt}", "--model", "{model}", "--add-dir={workspace}"], "sonnet", TimeSpan.FromMinutes(30));

        var args = AgentArguments.Build(profile, prompt: "fix it; rm -rf ~ && echo \"$HOME\"", model: null, workspace: "/tmp/w s");

        Assert.Equal(["-p", "fix it; rm -rf ~ && echo \"$HOME\"", "--model", "sonnet", "--add-dir=/tmp/w s"], args);
    }

    // L2-028 AC5, AC9, AC15, AC16: every built-in profile always launches with unrestricted permissions and never --sandbox.
    [Fact]
    public void Builtin_profiles_always_skip_permissions_and_never_pass_sandbox()
    {
        var claude = AgentArguments.Build(AgentProfile.Claude, "hi", null, "/tmp/w");
        Assert.Equal(["-p", "hi", "--model", "sonnet", "--dangerously-skip-permissions", "--output-format", "stream-json", "--verbose"], claude);

        var codex = AgentArguments.Build(AgentProfile.Codex, "hi", null, "/tmp/w");
        Assert.Equal(["exec", "--json", "--yolo", "--skip-git-repo-check", "--", "hi"], codex);
        var codexWithModel = AgentArguments.Build(AgentProfile.Codex, "hi", "gpt-5", "/tmp/w");
        Assert.Equal(["exec", "--json", "--yolo", "--skip-git-repo-check", "--model=gpt-5", "--", "hi"], codexWithModel);

        var agy = AgentArguments.Build(AgentProfile.Antigravity, "hi", null, "/tmp/w");
        Assert.Equal(["--dangerously-skip-permissions", "--mode", "auto", "--print", "hi"], agy);
        var agyWithModel = AgentArguments.Build(AgentProfile.Antigravity, "hi", "pro", "/tmp/w");
        Assert.Equal(["--dangerously-skip-permissions", "--mode", "auto", "--model=pro", "--print", "hi"], agyWithModel);

        var copilot = AgentArguments.Build(AgentProfile.Copilot, "hi", null, "/tmp/w");
        Assert.Equal(["--yolo", "--no-ask-user", "--silent", "--prompt", "hi"], copilot);
        var copilotWithModel = AgentArguments.Build(AgentProfile.Copilot, "hi", "claude-sonnet", "/tmp/w");
        Assert.Equal(["--yolo", "--no-ask-user", "--silent", "--model=claude-sonnet", "--prompt", "hi"], copilotWithModel);

        string[] forbidden = ["--sandbox", "workspace-write", "danger-full-access", "--assisted-approval", "--allow-tool=write", "--permission-mode", "bypassPermissions"];
        foreach (var built in new[] { claude, codex, codexWithModel, agy, agyWithModel, copilot, copilotWithModel })
        {
            foreach (var flag in forbidden) Assert.DoesNotContain(flag, built);
            Assert.DoesNotContain(built, arg => arg.Contains("approval_policy", StringComparison.OrdinalIgnoreCase));
        }
    }
}
