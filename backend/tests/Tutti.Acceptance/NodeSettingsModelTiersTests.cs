// Traces to: L2-311, L2-040
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Settings;

namespace Tutti.Acceptance;

public sealed class NodeSettingsModelTiersTests
{
    private static async Task<JsonElement> GetSettings(TestNode node) =>
        await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/node/settings");

    private static JsonElement Agent(JsonElement settings, string name) =>
        settings.GetProperty("agents").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name);

    // L2-311 AC4: GET returns built-in effective tiers and defaultTiers for every provider.
    [Fact]
    public async Task Settings_return_builtin_tiers_and_default_tiers()
    {
        await using var node = new TestNode();
        var settings = await GetSettings(node);

        var claude = Agent(settings, "claude");
        Assert.Equal("claude-fable-5-2", claude.GetProperty("tiers").GetProperty("frontier").GetString());
        Assert.Equal("Opus", claude.GetProperty("tiers").GetProperty("deep-work").GetString());
        Assert.Equal("Sonnet", claude.GetProperty("tiers").GetProperty("balanced").GetString());
        Assert.Equal("Haiku", claude.GetProperty("tiers").GetProperty("fast").GetString());
        Assert.Equal("claude-fable-5-2", claude.GetProperty("defaultTiers").GetProperty("frontier").GetString());

        var codex = Agent(settings, "codex");
        Assert.Equal("gpt-6.3-astra", codex.GetProperty("tiers").GetProperty("frontier").GetString());
        Assert.Equal("gpt-6.2-sol", codex.GetProperty("tiers").GetProperty("deep-work").GetString());
        Assert.Equal("gpt-6.1-terra", codex.GetProperty("tiers").GetProperty("balanced").GetString());
        Assert.Equal("gpt-6-luna", codex.GetProperty("tiers").GetProperty("fast").GetString());

        var agy = Agent(settings, "agy");
        Assert.Equal("gemini-4-carbon", agy.GetProperty("tiers").GetProperty("frontier").GetString());
        Assert.Equal("gemini-4-neon", agy.GetProperty("tiers").GetProperty("deep-work").GetString());
        Assert.Equal("gemini-helium", agy.GetProperty("tiers").GetProperty("balanced").GetString());
        Assert.Equal("gemini-4-hydrogen", agy.GetProperty("tiers").GetProperty("fast").GetString());
        Assert.Equal("gemini-4-hydrogen", agy.GetProperty("defaultTiers").GetProperty("fast").GetString());

        var copilot = Agent(settings, "copilot");
        Assert.Equal(JsonValueKind.Null, copilot.GetProperty("tiers").GetProperty("frontier").ValueKind);
        Assert.Equal(JsonValueKind.Null, copilot.GetProperty("defaultTiers").GetProperty("frontier").ValueKind);
    }

    // L2-311 AC4: PUT overrides and clears tiers per provider, persists across restarts, and Apply reflects them.
    [Fact]
    public async Task Tier_overrides_and_clears_persist_across_restarts_and_apply_to_profiles()
    {
        var data = Directory.CreateTempSubdirectory("tutti-tiers-").FullName;
        await using (var first = TestNode.WithData(data))
        {
            var client = await first.CreateSessionClientAsync();
            var response = await client.PutAsJsonAsync("/api/node/settings", new JsonObject
            {
                ["agents"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["name"] = "claude",
                        ["tiers"] = new JsonObject
                        {
                            ["frontier"] = "claude-astra-custom",
                            ["fast"] = null,
                        },
                    },
                    new JsonObject
                    {
                        ["name"] = "copilot",
                        ["tiers"] = new JsonObject
                        {
                            ["balanced"] = "gpt-5-mini",
                        },
                    },
                },
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = await response.Content.ReadFromJsonAsync<JsonElement>();
            var claude = Agent(saved, "claude");
            Assert.Equal("claude-astra-custom", claude.GetProperty("tiers").GetProperty("frontier").GetString());
            Assert.Equal("Opus", claude.GetProperty("tiers").GetProperty("deep-work").GetString());
            Assert.Equal(JsonValueKind.Null, claude.GetProperty("tiers").GetProperty("fast").ValueKind);
            Assert.Equal("Haiku", claude.GetProperty("defaultTiers").GetProperty("fast").GetString());
        }

        await using (var restarted = TestNode.WithData(data))
        {
            var settings = await GetSettings(restarted);
            var claude = Agent(settings, "claude");
            Assert.Equal("claude-astra-custom", claude.GetProperty("tiers").GetProperty("frontier").GetString());
            Assert.Equal(JsonValueKind.Null, claude.GetProperty("tiers").GetProperty("fast").ValueKind);

            var copilot = Agent(settings, "copilot");
            Assert.Equal("gpt-5-mini", copilot.GetProperty("tiers").GetProperty("balanced").GetString());

            var store = restarted.Services.GetRequiredService<NodeSettingsStore>();
            var registry = restarted.Services.GetRequiredService<AgentRegistry>();
            var appliedClaude = store.Apply(registry.Find("claude")!);
            Assert.Equal("claude-astra-custom", appliedClaude.ResolveModel(ModelTier.Frontier));
            Assert.Equal("Opus", appliedClaude.ResolveModel(ModelTier.DeepWork));
            Assert.Null(appliedClaude.ResolveModel(ModelTier.Fast));

            var appliedCopilot = store.Apply(registry.Find("copilot")!);
            Assert.Equal("gpt-5-mini", appliedCopilot.ResolveModel(ModelTier.Balanced));
        }
    }

    // L2-311 AC4: partial updates without tiers preserve saved tier overrides.
    [Fact]
    public async Task Partial_agent_update_without_tiers_preserves_saved_tiers()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var first = await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["agents"] = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = "codex",
                    ["tiers"] = new JsonObject { ["frontier"] = "codex-fable-v2" },
                },
            },
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["agents"] = new JsonArray
            {
                new JsonObject { ["name"] = "codex", ["timeoutSeconds"] = 900 },
            },
        });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var saved = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("codex-fable-v2", Agent(saved, "codex").GetProperty("tiers").GetProperty("frontier").GetString());
    }

    // L2-311 AC4: invalid tier keys, non-object tiers, and overlong model names are rejected with 400.
    [Theory]
    [InlineData("""{ "agents": [{ "name": "claude", "tiers": "fast" }] }""", "agents[0].tiers")]
    [InlineData("""{ "agents": [{ "name": "claude", "tiers": { "turbo": "x" } }] }""", "agents[0].tiers.turbo")]
    [InlineData("""{ "agents": [{ "name": "claude", "tiers": { "Frontier": "x" } }] }""", "agents[0].tiers.Frontier")]
    [InlineData("""{ "agents": [{ "name": "claude", "tiers": { "frontier": 123 } }] }""", "agents[0].tiers.frontier")]
    public async Task Invalid_tier_settings_are_rejected(string body, string field)
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var response = await client.PutAsync("/api/node/settings", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), $"no error for {field}: {errors}");
    }

    [Fact]
    public async Task Overlong_tier_model_name_is_rejected()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var tooLong = new string('a', NodeSettings.MaxModel + 1);
        var response = await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["agents"] = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = "claude",
                    ["tiers"] = new JsonObject { ["frontier"] = tooLong },
                },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("agents[0].tiers.frontier", out _), $"unexpected errors: {errors}");
    }
}
