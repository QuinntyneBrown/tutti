// Traces to: L2-311
using Microsoft.Extensions.Configuration;
using Tutti.Node.Agents;

namespace Tutti.Acceptance;

public class ModelTierDefaultsTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    // L2-311 AC1: canonical ordered tiers and built-in provider defaults.
    [Fact]
    public void Builtin_profiles_have_expected_four_model_tiers()
    {
        Assert.Equal([ModelTier.Frontier, ModelTier.DeepWork, ModelTier.Balanced, ModelTier.Fast], ModelTiers.All);
        Assert.Equal(["frontier", "deep-work", "balanced", "fast"], ModelTiers.All.Select(ModelTiers.Slug).ToArray());
        Assert.Equal(["Frontier", "Deep Work", "Balanced", "Fast"], ModelTiers.All.Select(ModelTiers.Label).ToArray());

        Assert.Equal("claude-fable-5-2", AgentProfile.Claude.ResolveModel(ModelTier.Frontier));
        Assert.Equal("Opus", AgentProfile.Claude.ResolveModel(ModelTier.DeepWork));
        Assert.Equal("Sonnet", AgentProfile.Claude.ResolveModel(ModelTier.Balanced));
        Assert.Equal("Haiku", AgentProfile.Claude.ResolveModel(ModelTier.Fast));

        Assert.Equal("gpt-6.3-astra", AgentProfile.Codex.ResolveModel(ModelTier.Frontier));
        Assert.Equal("gpt-6.2-sol", AgentProfile.Codex.ResolveModel(ModelTier.DeepWork));
        Assert.Equal("gpt-6.1-terra", AgentProfile.Codex.ResolveModel(ModelTier.Balanced));
        Assert.Equal("gpt-6-luna", AgentProfile.Codex.ResolveModel(ModelTier.Fast));

        Assert.Equal("gemini-4-carbon", AgentProfile.Antigravity.ResolveModel(ModelTier.Frontier));
        Assert.Equal("gemini-4-neon", AgentProfile.Antigravity.ResolveModel(ModelTier.DeepWork));
        Assert.Equal("gemini-helium", AgentProfile.Antigravity.ResolveModel(ModelTier.Balanced));
        Assert.Equal("gemini-4-hydrogen", AgentProfile.Antigravity.ResolveModel(ModelTier.Fast));

        foreach (var tier in ModelTiers.All)
            Assert.Null(AgentProfile.Copilot.ResolveModel(tier));
    }

    // L2-311 AC1: wire slug parsing accepts exact lowercase slugs only.
    [Theory]
    [InlineData("frontier", ModelTier.Frontier)]
    [InlineData("deep-work", ModelTier.DeepWork)]
    [InlineData("balanced", ModelTier.Balanced)]
    [InlineData("fast", ModelTier.Fast)]
    public void Valid_wire_slugs_parse_to_expected_tier(string slug, ModelTier expected)
    {
        Assert.True(ModelTiers.TryParse(slug, out var parsed));
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Frontier")]
    [InlineData("deep_work")]
    [InlineData("turbo")]
    public void Invalid_wire_slugs_fail_to_parse(string? slug)
    {
        Assert.False(ModelTiers.TryParse(slug, out _));
    }

    // L2-311 AC2: configuration overrides and clears tiers on built-in and custom profiles without altering launch flags.
    [Fact]
    public void Configuration_overrides_and_clears_provider_tiers()
    {
        var profiles = AgentProfile.FromConfiguration(Config(new()
        {
            ["Tutti:Agents:claude:Tiers:frontier"] = "claude-astra-2",
            ["Tutti:Agents:claude:Tiers:fast"] = "   ",
            ["Tutti:Agents:copilot:Tiers:balanced"] = "gpt-5-mini",
            ["Tutti:Agents:custom:Tiers:deep-work"] = "custom-deep",
            ["Tutti:Agents:custom:Tiers:unknown"] = "ignored",
        }));

        var claude = profiles.Single(p => p.Name == "claude");
        Assert.Equal("claude-astra-2", claude.ResolveModel(ModelTier.Frontier));
        Assert.Equal("Opus", claude.ResolveModel(ModelTier.DeepWork));
        Assert.Null(claude.ResolveModel(ModelTier.Fast));
        Assert.Contains("--dangerously-skip-permissions", claude.ArgumentTemplate);
        Assert.DoesNotContain("--sandbox", claude.ArgumentTemplate);

        var copilot = profiles.Single(p => p.Name == "copilot");
        Assert.Equal("gpt-5-mini", copilot.ResolveModel(ModelTier.Balanced));
        Assert.Null(copilot.ResolveModel(ModelTier.Frontier));
        Assert.Contains("--yolo", copilot.ArgumentTemplate);

        var custom = profiles.Single(p => p.Name == "custom");
        Assert.Equal("custom-deep", custom.ResolveModel(ModelTier.DeepWork));
        Assert.Null(custom.ResolveModel(ModelTier.Frontier));
    }

    // L2-311 AC3: ResolveModel(null) preserves DefaultModel fallback.
    [Fact]
    public void Null_tier_falls_back_to_default_model()
    {
        Assert.Equal("sonnet", AgentProfile.Claude.ResolveModel(null));
        Assert.Null(AgentProfile.Codex.ResolveModel(null));

        var profiles = AgentProfile.FromConfiguration(Config(new()
        {
            ["Tutti:Agents:codex:DefaultModel"] = "o3",
        }));
        var codex = profiles.Single(p => p.Name == "codex");
        Assert.Equal("o3", codex.ResolveModel(null));
        Assert.Equal("gpt-6.3-astra", codex.ResolveModel(ModelTier.Frontier));
    }
}
