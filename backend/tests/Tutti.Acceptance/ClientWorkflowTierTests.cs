// Traces to: L2-313, L2-285, L2-084
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Cli;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class ClientWorkflowTierTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-client-wf-tier-").FullName;
    private string _url = "", _token = "";
    private Guid _workflow;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<WorkingNode> NodeAsync()
    {
        var node = await WorkingNode.StartAsync(accepting: false, setup: n => _url = n.OnRealPort());
        (_token, var tokenId) = await JobEventStreamTests.TokenAsync(node.Node, "Workflow CLI");
        var definition = Definition(Card(1), Card(2, 1));
        definition["modelTier"] = "balanced";
        definition["cards"]![1]!["modelTier"] = "fast";
        _workflow = Guid.NewGuid();
        await node.PostAsync("/api/workflows/templates", new { id = _workflow, definition, revision = 0 });
        Assert.True((await node.Client.PatchAsJsonAsync($"/api/client-tokens/{tokenId}", new { workflows = new[] { _workflow } })).IsSuccessStatusCode);
        return node;
    }

    // L2-313 AC3: POST /api/client/workflows/{id}/runs overrides workflow default tier, keeps card override, validates, and hashes key.
    [Fact]
    public async Task Client_workflow_start_overrides_model_tier_and_checks_idempotency_and_validation()
    {
        await using var node = await NodeAsync();
        using var api = node.Node.CreateClient();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        var req = new HttpRequestMessage(HttpMethod.Post, $"/api/client/workflows/{_workflow}/runs")
        {
            Content = JsonContent.Create(new { parameters = new { }, modelTier = "frontier" }),
        };
        req.Headers.Add("Idempotency-Key", "tier-key-1");
        var resp = await api.SendAsync(req);
        Assert.Equal(HttpStatusCode.Accepted, resp.StatusCode);
        var runId = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("runId").GetGuid();

        Assert.Equal("frontier", (await node.JobAsync(runId, 1)).Draft.ModelTier);
        Assert.Equal("fast", (await node.JobAsync(runId, 2)).Draft.ModelTier);

        // Same key with a different modelTier returns 422.
        var conflictReq = new HttpRequestMessage(HttpMethod.Post, $"/api/client/workflows/{_workflow}/runs")
        {
            Content = JsonContent.Create(new { parameters = new { }, modelTier = "deep-work" }),
        };
        conflictReq.Headers.Add("Idempotency-Key", "tier-key-1");
        var conflictResp = await api.SendAsync(conflictReq);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, conflictResp.StatusCode);

        // Invalid modelTier returns 400 naming modelTier.
        var invalidResp = await api.PostAsJsonAsync($"/api/client/workflows/{_workflow}/runs", new { parameters = new { }, modelTier = "turbo" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);
        var errors = (await invalidResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("modelTier", out _), $"expected modelTier error: {errors}");
    }

    // L2-313 AC3: tutti start --tier passes modelTier and rejects invalid tiers with exit code 2.
    [Fact]
    public async Task Tutti_start_supports_tier_option_and_rejects_invalid_tier()
    {
        await using var node = await NodeAsync();
        var env = new Dictionary<string, string> { ["TUTTI_TOKEN"] = _token, ["TUTTI_URL"] = _url };

        var ok = await TuttiCliTests.TuttiAsync(["start", _workflow.ToString(), "--tier", "deep-work"], env, _folder);
        Assert.True(ok.Exit == 0, ok.Err);
        var runId = Guid.Parse(ok.Out.Trim());
        Assert.Equal("deep-work", (await node.JobAsync(runId, 1)).Draft.ModelTier);
        Assert.Equal("fast", (await node.JobAsync(runId, 2)).Draft.ModelTier);

        var bad = await TuttiCliTests.TuttiAsync(["start", _workflow.ToString(), "--tier", "invalid"], env, _folder);
        Assert.Equal(ExitCodes.Usage, bad.Exit);
    }
}
