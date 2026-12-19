// Traces to: L2-028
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
        var run = Assert.Single(node.Services.GetRequiredService<FakeProcessRunner>().Runs);
        Assert.Equal(["--version"], run.Arguments);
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
}
