// Traces to: L2-312, L2-028, L2-030, L2-272
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Ledger;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class WorkerModelTierTests
{
    private static async Task InstallAgents(TestNode node, params string[] names)
    {
        var bin = Directory.CreateTempSubdirectory("tutti-tier-bin-").FullName;
        var ext = OperatingSystem.IsWindows() ? ".exe" : "";
        foreach (var name in names) File.WriteAllText(Path.Combine(bin, name + ext), "");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (_, _) =>
            Task.FromResult(FakeProcessRunner.Exit(0, "1.0.0"));
        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
    }

    // L2-312 AC3: built-in tier defaults pass exact --model argument and record Run.Model on completion.
    [Theory]
    [InlineData("frontier", "claude-fable-5-2")]
    [InlineData("deep-work", "Opus")]
    [InlineData("balanced", "Sonnet")]
    [InlineData("fast", "Haiku")]
    public async Task Worker_passes_tier_model_to_claude_and_records_run_model(string tier, string expectedModel)
    {
        await using var node = new TestNode();
        await InstallAgents(node, "claude");
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var client = await node.CreateSessionClientAsync();

        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = $"Tier {tier}",
            ["prompt"] = $"Work on {tier}",
            ["modelTier"] = tier,
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        await TestNode.Eventually(() => node.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status == JobStatus.Succeeded);

        var run = Assert.Single(runner.Runs);
        var modelIdx = run.Arguments.ToList().IndexOf("--model");
        Assert.True(modelIdx >= 0 && modelIdx + 1 < run.Arguments.Count);
        Assert.Equal(expectedModel, run.Arguments[modelIdx + 1]);
        Assert.Contains("--dangerously-skip-permissions", run.Arguments);
        Assert.DoesNotContain("--sandbox", run.Arguments);

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.Equal(expectedModel, detail.GetProperty("run").GetProperty("model").GetString());
    }

    // L2-312 AC3: priority failover skips top provider when tier is cleared and picks next provider configured for the tier.
    [Fact]
    public async Task Worker_falls_back_to_next_priority_provider_when_top_provider_lacks_tier()
    {
        await using var node = new TestNode();
        await InstallAgents(node, "codex", "claude");
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var client = await node.CreateSessionClientAsync();

        // Clear Frontier on codex (top priority) and customize Frontier on claude.
        var save = await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["agents"] = new JsonArray
            {
                new JsonObject { ["name"] = "codex", ["tiers"] = new JsonObject { ["frontier"] = null } },
                new JsonObject { ["name"] = "claude", ["tiers"] = new JsonObject { ["frontier"] = "Astra-Custom" } },
            },
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);

        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Frontier failover",
            ["prompt"] = "Solve hard problem",
            ["modelTier"] = "frontier",
        });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        await TestNode.Eventually(() => node.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status == JobStatus.Succeeded);

        var run = Assert.Single(runner.Runs);
        Assert.Contains("claude", Path.GetFileNameWithoutExtension(run.Executable), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Astra-Custom", run.Arguments);
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.Equal("claude", detail.GetProperty("run").GetProperty("agent").GetString());
        Assert.Equal("Astra-Custom", detail.GetProperty("run").GetProperty("model").GetString());
    }

    // L2-312 AC3: Codex and Antigravity pass --model=<tier model> with unrestricted launch flags intact.
    [Theory]
    [InlineData("frontier", "gpt-6.3-astra")]
    [InlineData("deep-work", "gpt-6.2-sol")]
    [InlineData("balanced", "gpt-6.1-terra")]
    public async Task Codex_and_antigravity_pass_resolved_tier_model_with_unrestricted_flags(string tier, string expectedModel)
    {
        await using var node = new TestNode();
        await InstallAgents(node, "codex", "agy");
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var client = await node.CreateSessionClientAsync();

        var rCodex = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = $"Codex {tier}",
            ["prompt"] = "Analyze architecture",
            ["modelTier"] = tier,
            ["requiredCapabilities"] = new JsonArray("agent:codex"),
        });
        var idCodex = (await rCodex.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => node.Services.GetRequiredService<LedgerStore>().GetJob(idCodex)?.Status == JobStatus.Succeeded);

        var rAgy = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Antigravity fast",
            ["prompt"] = "Quick check",
            ["modelTier"] = "fast",
            ["requiredCapabilities"] = new JsonArray("agent:agy"),
        });
        var idAgy = (await rAgy.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => node.Services.GetRequiredService<LedgerStore>().GetJob(idAgy)?.Status == JobStatus.Succeeded);

        var codexRun = runner.Runs.Single(r => Path.GetFileNameWithoutExtension(r.Executable).Equals("codex", StringComparison.OrdinalIgnoreCase));
        Assert.Contains($"--model={expectedModel}", codexRun.Arguments);
        Assert.Contains("--yolo", codexRun.Arguments);

        var agyRun = runner.Runs.Single(r => Path.GetFileNameWithoutExtension(r.Executable).Equals("agy", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("--model=gemini-4-hydrogen", agyRun.Arguments);
        Assert.Contains("--dangerously-skip-permissions", agyRun.Arguments);
    }

    // L2-312 AC3: AgentArguments.Resume preserves the resolved tier model.
    [Fact]
    public void Resume_preserves_resolved_tier_model()
    {
        var claudeArgs = AgentArguments.Resume(AgentProfile.Claude, "continue", "sess-1", "/w", "Opus");
        Assert.Contains("--model", claudeArgs);
        Assert.Equal("Opus", claudeArgs[claudeArgs.ToList().IndexOf("--model") + 1]);
        Assert.Contains("--resume", claudeArgs);

        var codexArgs = AgentArguments.Resume(AgentProfile.Codex, "continue", "sess-2", "/w", "gpt-6.3-astra");
        Assert.Contains("--model=gpt-6.3-astra", codexArgs);
        Assert.Contains("resume", codexArgs);
    }
}
