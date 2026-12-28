// Traces to: L2-313, L2-090, L2-108, L2-261
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public sealed class WorkflowModelTierTests
{
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    // L2-313 AC1: workflow-level tier applies to steps, card-level overrides it, and nested workflows inherit or override cleanly.
    [Fact]
    public void Workflow_and_card_model_tier_precedence_and_nested_inheritance()
    {
        var childInherited = new WorkflowDefinition("Child Inherit", [
            new WorkflowCard(1, 0, 0, "Child Default", "Do child work", []),
            new WorkflowCard(2, 100, 0, "Child Fast", "Do quick check", [1], ModelTier: "fast"),
        ]);
        var childOverride = new WorkflowDefinition("Child Override", [
            new WorkflowCard(1, 0, 0, "Child Frontier", "Hard task", []),
        ], ModelTier: "frontier");

        var parent = new WorkflowDefinition("Parent", [
            new WorkflowCard(1, 0, 0, "Parent Default", "Plan", []),
            new WorkflowCard(2, 100, 0, "Parent Balanced", "Build", [1], ModelTier: "balanced"),
            new WorkflowCard(3, 200, 0, "Nested Inherit", "", [2], Kind: "workflow", Workflow: childInherited),
            new WorkflowCard(4, 300, 0, "Nested Override", "", [2], Kind: "workflow", Workflow: childOverride),
        ], ModelTier: "deep-work");

        var plan = parent.Plan();
        Assert.Equal("deep-work", plan.Single(s => s.Card.Id == 1).Draft!.ModelTier);
        Assert.Equal("balanced", plan.Single(s => s.Card.Id == 2).Draft!.ModelTier);

        var effInherited = childInherited.Effective(parent.LocalOnly, parent.RequiredAgent, parent.Unattended, parent.ModelTier);
        var inheritedPlan = effInherited.Plan();
        Assert.Equal("deep-work", inheritedPlan.Single(s => s.Card.Id == 1).Draft!.ModelTier);
        Assert.Equal("fast", inheritedPlan.Single(s => s.Card.Id == 2).Draft!.ModelTier);

        var effOverride = childOverride.Effective(parent.LocalOnly, parent.RequiredAgent, parent.Unattended, parent.ModelTier);
        Assert.Equal("frontier", effOverride.Plan().Single().Draft!.ModelTier);
    }

    // L2-313 AC1: invalid tiers and tiers on pause or workflow cards are rejected.
    [Fact]
    public void Invalid_workflow_or_card_model_tier_is_rejected()
    {
        var badWorkflow = new WorkflowDefinition("Bad", [new WorkflowCard(1, 0, 0, "A", "Prompt", [])], ModelTier: "turbo");
        Assert.Throws<WorkflowException>(() => badWorkflow.Plan());

        var badCard = new WorkflowDefinition("Bad Card", [new WorkflowCard(1, 0, 0, "A", "Prompt", [], ModelTier: "Frontier")]);
        Assert.Throws<WorkflowException>(() => badCard.Plan());

        var pauseWithTier = new WorkflowDefinition("Pause", [new WorkflowCard(1, 0, 0, "Wait", "Check", [], Kind: "pause", ModelTier: "fast")]);
        Assert.Throws<WorkflowException>(() => pauseWithTier.Plan());

        var nestedCardWithTier = new WorkflowDefinition("Nested", [
            new WorkflowCard(1, 0, 0, "Sub", "", [], Kind: "workflow",
                Workflow: new WorkflowDefinition("Inner", [new WorkflowCard(1, 0, 0, "J", "P", [])]), ModelTier: "fast"),
        ]);
        Assert.Throws<WorkflowException>(() => nestedCardWithTier.Plan());
    }

    // L2-313 AC1: running a workflow stamps modelTier onto created jobs and readiness preview checks tier eligibility.
    [Fact]
    public async Task Workflow_run_and_readiness_preview_use_effective_model_tier()
    {
        await using var node = new TestNode();
        node.JoinFactory(Studio);
        await node.InstallFakeAgentAsync();

        var client = await node.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["accepting"] = true,
            ["agents"] = new JsonArray
            {
                new JsonObject { ["name"] = "claude", ["tiers"] = new JsonObject { ["frontier"] = null } },
            },
        });

        var def = new JsonObject
        {
            ["title"] = "Mixed Tiers",
            ["modelTier"] = "frontier",
            ["cards"] = new JsonArray
            {
                new JsonObject { ["id"] = 1, ["x"] = 0, ["y"] = 0, ["title"] = "Needs Frontier", ["prompt"] = "Hard", ["after"] = new JsonArray() },
                new JsonObject { ["id"] = 2, ["x"] = 100, ["y"] = 0, ["title"] = "Runs Fast", ["prompt"] = "Easy", ["after"] = new JsonArray(), ["modelTier"] = "fast" },
            },
        };

        var previewResp = await client.PostAsJsonAsync("/api/diagnostics/preview", def);
        Assert.Equal(HttpStatusCode.OK, previewResp.StatusCode);
        var preview = await previewResp.Content.ReadFromJsonAsync<JsonElement>();
        var cards = preview.GetProperty("cards").EnumerateArray().ToArray();
        var frontierCard = cards.Single(c => c.GetProperty("id").GetInt32() == 1);
        var fastCard = cards.Single(c => c.GetProperty("id").GetInt32() == 2);

        Assert.False(frontierCard.GetProperty("canStart").GetBoolean());
        Assert.Contains("tier:frontier", frontierCard.GetProperty("matrix")[0].GetProperty("missing").EnumerateArray().Select(x => x.GetString()));
        Assert.True(fastCard.GetProperty("canStart").GetBoolean());

        var runResp = await client.PostAsJsonAsync("/api/workflows", new JsonObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["definition"] = def,
        });
        Assert.Equal(HttpStatusCode.Accepted, runResp.StatusCode);
        var run = await runResp.Content.ReadFromJsonAsync<JsonElement>();
        var jobs = run.GetProperty("jobs").EnumerateArray().ToArray();
        var store = node.Services.GetRequiredService<LedgerStore>();

        var job1 = store.GetJob(jobs.Single(j => j.GetProperty("cardId").GetInt32() == 1).GetProperty("jobId").GetGuid())!;
        var job2 = store.GetJob(jobs.Single(j => j.GetProperty("cardId").GetInt32() == 2).GetProperty("jobId").GetGuid())!;
        Assert.Equal("frontier", job1.Draft.ModelTier);
        Assert.Equal("fast", job2.Draft.ModelTier);
    }
}
