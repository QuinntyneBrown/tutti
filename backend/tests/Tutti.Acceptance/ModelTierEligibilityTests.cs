// Traces to: L2-312, L2-022, L2-069, L2-271
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Scheduling;
using Tutti.Node.Settings;

namespace Tutti.Acceptance;

public sealed class ModelTierEligibilityTests
{
    // L2-312 AC2: installed providers advertise tier:<slug> and agent:<name>:tier:<slug>; clearing a tier removes them.
    [Fact]
    public async Task Node_advertises_configured_model_tiers_for_installed_agents()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();

        var info = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/node");
        var caps = info.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()!).ToArray();

        Assert.Contains("tier:frontier", caps);
        Assert.Contains("tier:deep-work", caps);
        Assert.Contains("tier:balanced", caps);
        Assert.Contains("tier:fast", caps);
        Assert.Contains("agent:claude:tier:frontier", caps);
        Assert.Contains("agent:claude:tier:fast", caps);
        Assert.DoesNotContain("agent:codex:tier:frontier", caps);

        // Clearing claude's frontier tier removes tier:frontier and agent:claude:tier:frontier.
        var client = await node.CreateSessionClientAsync();
        var save = await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["agents"] = new JsonArray
            {
                new JsonObject { ["name"] = "claude", ["tiers"] = new JsonObject { ["frontier"] = null } },
            },
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);

        var after = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/node");
        var capsAfter = after.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()!).ToArray();
        Assert.DoesNotContain("tier:frontier", capsAfter);
        Assert.DoesNotContain("agent:claude:tier:frontier", capsAfter);
        Assert.Contains("tier:deep-work", capsAfter);
    }

    // L2-312 AC2: Eligibility.Required maps modelTier to tier:<slug> or agent:<name>:tier:<slug>, and Waiting describes it plainly.
    [Fact]
    public void Eligibility_and_waiting_require_and_describe_model_tiers()
    {
        var untargeted = new JobDraft { Title = "T", Prompt = "P", ModelTier = "frontier" };
        Assert.Contains("tier:frontier", Eligibility.Required(untargeted));

        var targeted = new JobDraft
        {
            Title = "T", Prompt = "P", ModelTier = "deep-work",
            RequiredCapabilities = ["agent:codex"],
        };
        Assert.Contains("agent:codex:tier:deep-work", Eligibility.Required(targeted));
        Assert.DoesNotContain("tier:deep-work", Eligibility.Required(targeted));

        var onlyClaude = new Candidate(Accepting: true, FreeSlots: 1, Capabilities: ["agent:claude", "tier:deep-work", "agent:claude:tier:deep-work"]);
        var waitingTargeted = Waiting.For(targeted, [onlyClaude], "Studio");
        Assert.NotNull(waitingTargeted);
        Assert.Equal(JobWaiting.MissingCapabilities, waitingTargeted.Reason);
        Assert.Contains("codex Deep Work model tier", waitingTargeted.Message);

        var noFrontier = new Candidate(Accepting: true, FreeSlots: 1, Capabilities: ["agent:claude", "tier:balanced", "agent:claude:tier:balanced"]);
        var waitingUntargeted = Waiting.For(untargeted, [noFrontier], "Studio");
        Assert.NotNull(waitingUntargeted);
        Assert.Equal(JobWaiting.MissingCapabilities, waitingUntargeted.Reason);
        Assert.Contains("Frontier model tier", waitingUntargeted.Message);
    }

    // L2-312 AC2: a job stays queued with a waiting reason when no computer supports its tier.
    [Fact]
    public async Task Job_with_unconfigured_tier_waits_with_plain_reason()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["agents"] = new JsonArray
            {
                new JsonObject { ["name"] = "claude", ["tiers"] = new JsonObject { ["frontier"] = null } },
            },
        });

        var submitted = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Need frontier",
            ["prompt"] = "Think hard",
            ["modelTier"] = "frontier",
        });
        Assert.Equal(HttpStatusCode.Accepted, submitted.StatusCode);
        var body = await submitted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("missing-capabilities", body.GetProperty("waiting").GetProperty("reason").GetString());
        Assert.Contains("Frontier model tier", body.GetProperty("waiting").GetProperty("message").GetString());

        var id = body.GetProperty("jobId").GetGuid();
        Assert.Equal(JobStatus.Queued, node.Services.GetRequiredService<LedgerStore>().GetJob(id)!.Status);
    }

    // L2-312 AC2 & L2-271: suspended agent reports agent-limit rather than missing-capabilities for a tier job.
    [Fact]
    public void Suspended_agent_reports_usage_limit_for_tiered_job()
    {
        var draft = new JobDraft { Title = "T", Prompt = "P", ModelTier = "frontier" };
        var until = DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds();
        var computer = new Candidate(Accepting: true, FreeSlots: 1, Capabilities: [$"{AgentRegistry.SuspendedPrefix}claude:usage-limit:{until}"]);

        var waiting = Waiting.For(draft, [computer], "Studio");
        Assert.NotNull(waiting);
        Assert.Equal(JobWaiting.AgentLimit, waiting.Reason);
        Assert.Equal("claude", waiting.Agent);
    }
}
