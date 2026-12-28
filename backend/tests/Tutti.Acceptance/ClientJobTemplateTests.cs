// Traces to: L2-317
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Cli;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public sealed class ClientJobTemplateTests
{
    private static readonly FactoryMembership Factory = new(Guid.NewGuid(), "Client Job Template Factory", new byte[32]);

    private static async Task<(Guid TemplateId, string Secret, Guid TokenId)> SetupAsync(TestNode node)
    {
        using var owner = await node.CreateSessionClientAsync();
        var templateId = Guid.NewGuid();
        var save = await owner.PostAsJsonAsync("/api/jobs/templates", new
        {
            id = templateId,
            revision = 0,
            definition = new
            {
                title = "Release notes",
                prompt = "Write release notes for {{service}} in {{format}} (secret-prompt-text).",
                modelTier = "balanced",
                repository = new { url = "https://example.org/secret-repo" },
                parameters = new object[]
                {
                    new { name = "service" },
                    new { name = "format", defaultValue = "markdown" },
                },
            },
        });
        save.EnsureSuccessStatusCode();

        var created = await owner.PostAsJsonAsync("/api/client-tokens", new { name = "Release bot" });
        created.EnsureSuccessStatusCode();
        var body = (await created.Content.ReadFromJsonAsync<JsonObject>())!;
        var tokenId = body["id"]!.GetValue<Guid>();
        var secret = body["token"]!.GetValue<string>();
        var patch = await owner.PatchAsJsonAsync($"/api/client-tokens/{tokenId}", new { jobTemplates = new[] { templateId } });
        patch.EnsureSuccessStatusCode();
        return (templateId, secret, tokenId);
    }

    [Fact]
    public async Task Token_validates_job_templates_and_client_sees_only_allowed_metadata()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        using var owner = await node.CreateSessionClientAsync();
        var (templateId, secret, tokenId) = await SetupAsync(node);

        // Unknown template ID rejected.
        var bad = await owner.PatchAsJsonAsync($"/api/client-tokens/{tokenId}", new { jobTemplates = new[] { Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var client = node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", secret);
        var list = (await client.GetFromJsonAsync<JsonArray>("/api/client/job-templates"))!;
        var item = Assert.Single(list)!.AsObject();
        Assert.Equal(templateId, item["id"]!.GetValue<Guid>());
        Assert.Equal("Release notes", item["title"]!.GetValue<string>());
        Assert.DoesNotContain("secret-prompt-text", item.ToJsonString());
        Assert.DoesNotContain("secret-repo", item.ToJsonString());
        Assert.DoesNotContain("markdown", item.ToJsonString());
        var parameters = item["parameters"]!.AsArray();
        Assert.Equal(2, parameters.Count);
        Assert.True(parameters[0]!["required"]!.GetValue<bool>());
        Assert.False(parameters[1]!["required"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Client_starts_job_template_with_parameters_tier_idempotency_and_privacy()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var (templateId, secret, tokenId) = await SetupAsync(node);
        var client = node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", secret);

        // Missing required param -> 400 job-parameters-invalid
        var missing = await client.PostAsJsonAsync($"/api/client/job-templates/{templateId}/jobs", new { parameters = new { } });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var missingBody = (await missing.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("job-parameters-invalid", missingBody["code"]!.GetValue<string>());

        // Unknown template -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/client/job-templates/{Guid.NewGuid()}/jobs", new { parameters = new { service = "api" } })).StatusCode);

        // Valid start with Idempotency-Key and modelTier override
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/client/job-templates/{templateId}/jobs")
        {
            Content = JsonContent.Create(new { parameters = new { service = "billing" }, modelTier = "fast" }),
        };
        req.Headers.Add("Idempotency-Key", "rel-1");
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Accepted, resp.StatusCode);
        var started = (await resp.Content.ReadFromJsonAsync<JsonObject>())!;
        var jobId = started["jobId"]!.GetValue<Guid>();
        Assert.Equal(templateId, started["templateId"]!.GetValue<Guid>());
        Assert.False(started["deduplicated"]!.GetValue<bool>());

        var job = node.Services.GetRequiredService<LedgerStore>().GetJob(jobId)!;
        Assert.Equal("Write release notes for billing in markdown (secret-prompt-text).", job.Draft.Prompt);
        Assert.Equal("fast", job.Draft.ModelTier);
        Assert.Equal(tokenId, job.Client?.Id);

        // Replay returns same job
        using var replay = new HttpRequestMessage(HttpMethod.Post, $"/api/client/job-templates/{templateId}/jobs")
        {
            Content = JsonContent.Create(new { parameters = new { service = "billing" }, modelTier = "fast" }),
        };
        replay.Headers.Add("Idempotency-Key", "rel-1");
        var replayResp = await client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.Accepted, replayResp.StatusCode);
        Assert.Equal("true", replayResp.Headers.GetValues("Idempotency-Replayed").Single());

        // Same key with different body -> 422
        using var mismatch = new HttpRequestMessage(HttpMethod.Post, $"/api/client/job-templates/{templateId}/jobs")
        {
            Content = JsonContent.Create(new { parameters = new { service = "other" }, modelTier = "fast" }),
        };
        mismatch.Headers.Add("Idempotency-Key", "rel-1");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.SendAsync(mismatch)).StatusCode);

        // Revoke -> 401
        using var owner = await node.CreateSessionClientAsync();
        (await owner.DeleteAsync($"/api/client-tokens/{tokenId}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/client/job-templates")).StatusCode);
    }

    [Fact]
    public async Task Cli_lists_and_runs_saved_job_template()
    {
        await using var node = new TestNode();
        var baseUrl = node.OnRealPort().TrimEnd('/');
        node.JoinFactory(Factory);
        var (templateId, secret, _) = await SetupAsync(node);

        var listOut = new StringWriter();
        var listErr = new StringWriter();
        var listCode = await TuttiCli.RunAsync(["job-templates", "--url", baseUrl],
            new CliContext(name => name == "TUTTI_TOKEN" ? secret : null, TextReader.Null, listOut, listErr, Path.GetTempPath()));
        Assert.Equal(ExitCodes.Ok, listCode);
        Assert.Contains(templateId.ToString(), listOut.ToString());
        Assert.Contains("Release notes", listOut.ToString());

        var runOut = new StringWriter();
        var runErr = new StringWriter();
        var runCode = await TuttiCli.RunAsync(["run", "Release notes", "--param", "service=billing", "--tier", "fast", "--url", baseUrl],
            new CliContext(name => name == "TUTTI_TOKEN" ? secret : null, TextReader.Null, runOut, runErr, Path.GetTempPath()));
        Assert.Equal(ExitCodes.Ok, runCode);
        var jobId = Guid.Parse(runOut.ToString().Trim());
        var job = node.Services.GetRequiredService<LedgerStore>().GetJob(jobId)!;
        Assert.Equal("fast", job.Draft.ModelTier);
        Assert.Contains("billing", job.Draft.Prompt);
    }
}
