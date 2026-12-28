// Traces to: L2-313, L2-091, L2-093, L2-098
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class WorkflowModelTierPersistenceTests
{
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    // L2-313 AC2: templates, workflow files (download/upload), and schedules preserve workflow and card modelTier.
    [Fact]
    public async Task Templates_files_and_schedules_roundtrip_model_tier()
    {
        await using var node = new TestNode();
        node.JoinFactory(Studio);
        var client = await node.CreateSessionClientAsync();

        var def = new JsonObject
        {
            ["title"] = "Tiered Template",
            ["modelTier"] = "deep-work",
            ["cards"] = new JsonArray
            {
                new JsonObject { ["id"] = 1, ["x"] = 0, ["y"] = 0, ["title"] = "Plan", ["prompt"] = "Plan work", ["after"] = new JsonArray(), ["modelTier"] = "frontier" },
                new JsonObject { ["id"] = 2, ["x"] = 100, ["y"] = 0, ["title"] = "Build", ["prompt"] = "Build work", ["after"] = new JsonArray(1) },
            },
        };

        var savedResp = await client.PostAsJsonAsync("/api/workflows/templates", new JsonObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["revision"] = 0,
            ["definition"] = def,
        });
        Assert.Equal(HttpStatusCode.OK, savedResp.StatusCode);
        var templateId = (await savedResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var loaded = await client.GetFromJsonAsync<JsonElement>($"/api/workflows/templates/{templateId}");
        Assert.Equal("deep-work", loaded.GetProperty("definition").GetProperty("modelTier").GetString());
        Assert.Equal("frontier", loaded.GetProperty("definition").GetProperty("cards")[0].GetProperty("modelTier").GetString());
        Assert.False(loaded.GetProperty("definition").GetProperty("cards")[1].TryGetProperty("modelTier", out _));

        var downloaded = await client.GetStringAsync($"/api/workflows/templates/{templateId}/download");
        Assert.Contains("\"modelTier\": \"deep-work\"", downloaded);
        Assert.Contains("\"modelTier\": \"frontier\"", downloaded);

        var uploaded = await client.PostAsync("/api/workflows/upload", new StringContent(downloaded, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var uploadedDef = await uploaded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("deep-work", uploadedDef.GetProperty("modelTier").GetString());
        Assert.Equal("frontier", uploadedDef.GetProperty("cards")[0].GetProperty("modelTier").GetString());

        var badUpload = downloaded.Replace("\"frontier\"", "\"invalid-tier\"");
        var badResp = await client.PostAsync("/api/workflows/upload", new StringContent(badUpload, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);

        var schedResp = await client.PostAsJsonAsync("/api/schedules", new JsonObject
        {
            ["startAt"] = DateTimeOffset.UtcNow.AddHours(2).ToString("O"),
            ["definition"] = def.DeepClone(),
        });
        Assert.Equal(HttpStatusCode.Created, schedResp.StatusCode);
        var schedules = node.Services.GetRequiredService<WorkSchedules>().Due(DateTimeOffset.UtcNow.AddHours(3));
        var due = Assert.Single(schedules);
        Assert.Equal("deep-work", due.Request.Definition!.ModelTier);
        Assert.Equal("frontier", due.Request.Definition.Cards[0].ModelTier);
    }

    // L2-313 AC2: generated tasks inherit parent.Draft.ModelTier.
    [Fact]
    public async Task Generated_tasks_inherit_parent_model_tier()
    {
        await using var node = new TestNode();
        node.JoinFactory(Studio);
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true });

        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (req, _) =>
        {
            if (req.Environment?.TryGetValue(JobOutputReader.EnvironmentVariable, out var path) == true && path is not null)
                File.WriteAllText(path, """{"tasks":[{"title":"Child task","prompt":"Execute child"}]}""");
            return Task.FromResult((new[] { "planned" } as IReadOnlyList<string>, new AgentRunResult(0, false)));
        };

        var runId = Guid.NewGuid();
        var startResp = await client.PostAsJsonAsync("/api/workflows", new JsonObject
        {
            ["id"] = runId.ToString(),
            ["definition"] = new JsonObject
            {
                ["title"] = "Generator Tier",
                ["modelTier"] = "balanced",
                ["cards"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = 1, ["x"] = 0, ["y"] = 0,
                        ["title"] = "Generate", ["prompt"] = "Make tasks", ["after"] = new JsonArray(),
                        ["generation"] = "auto",
                        ["modelTier"] = "deep-work",
                    },
                },
            },
        });
        Assert.Equal(HttpStatusCode.Accepted, startResp.StatusCode);

        var service = node.Services.GetRequiredService<WorkflowService>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        Guid? childId = null;
        await TestNode.Eventually(() =>
        {
            service.Tick();
            var run = node.Services.GetRequiredService<WorkflowStore>().Get(runId);
            childId = run?.TaskLists?.FirstOrDefault()?.Tasks.FirstOrDefault()?.JobId;
            return childId is not null;
        });

        var childJob = store.GetJob(childId!.Value)!;
        Assert.Equal("deep-work", childJob.Draft.ModelTier);
    }

    // L2-313 AC2: resuming a cancelled/failed workflow step preserves its modelTier.
    [Fact]
    public async Task Resumed_workflow_step_preserves_model_tier()
    {
        await using var node = new TestNode();
        node.JoinFactory(Studio);
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = false });

        var runId = Guid.NewGuid();
        var startResp = await client.PostAsJsonAsync("/api/workflows", new JsonObject
        {
            ["id"] = runId.ToString(),
            ["definition"] = new JsonObject
            {
                ["title"] = "Resume Tier",
                ["modelTier"] = "frontier",
                ["cards"] = new JsonArray
                {
                    new JsonObject { ["id"] = 1, ["x"] = 0, ["y"] = 0, ["title"] = "Step", ["prompt"] = "Do it", ["after"] = new JsonArray() },
                },
            },
        });
        Assert.Equal(HttpStatusCode.Accepted, startResp.StatusCode);
        var originalJobId = (await startResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobs")[0].GetProperty("jobId").GetGuid();
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsync($"/api/jobs/{originalJobId}/cancel", null)).StatusCode);

        var ledger = node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal(JobStatus.Cancelled, ledger.GetJob(originalJobId)!.Status);

        var resumeResp = await client.PostAsJsonAsync($"/api/workflows/{runId}/resume", new JsonObject
        {
            ["steps"] = new JsonArray { new JsonObject { ["jobId"] = originalJobId.ToString() } },
        });
        Assert.Equal(HttpStatusCode.OK, resumeResp.StatusCode);
        var resumed = await resumeResp.Content.ReadFromJsonAsync<JsonElement>();
        var newJobId = resumed.GetProperty("jobs")[0].GetProperty("jobId").GetGuid();
        Assert.NotEqual(originalJobId, newJobId);
        Assert.Equal("frontier", ledger.GetJob(newJobId)!.Draft.ModelTier);
    }
}
