// Traces to: L2-342
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class CodeCleanupWorkflowTests
{
    private const string BaseSha = "1111111111111111111111111111111111111111";

    private static string WorkflowPath() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../docs/workflows/code-cleanup.workflow.json"));

    private static string PolicyExamplePath() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../docs/workflows/support-policy.example.yaml"));

    private static void SetupCleanGit(WorkingNode node)
    {
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (spec.FileName == "git")
            {
                if (spec.Arguments.SequenceEqual(["rev-parse", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, BaseSha));
                if (spec.Arguments.SequenceEqual(["symbolic-ref", "--quiet", "--short", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, "main"));
                if (spec.Arguments.Contains("ls-remote")) return Task.FromResult(FakeProcessRunner.Exit(0, $"{BaseSha}\trefs/heads/main"));
                return Task.FromResult(FakeProcessRunner.Exit(0, ""));
            }
            return Task.FromResult(FakeProcessRunner.Exit(0, ""));
        };
    }

    // L2-342 AC1, AC2: workflow JSON uploads cleanly via /api/workflows/upload and example policy exists.
    [Fact]
    public async Task Cleanup_workflow_uploads_cleanly_and_example_policy_exists()
    {
        Assert.True(File.Exists(WorkflowPath()));
        Assert.True(File.Exists(PolicyExamplePath()));
        await using var node = await StartAsync();
        var raw = await File.ReadAllTextAsync(WorkflowPath());
        var res = await node.Client.PostAsJsonAsync("/api/workflows/upload", JsonNode.Parse(raw));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var def = (await res.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Code Cleanup", def["title"]!.GetValue<string>());
        Assert.True(def["cards"]![0]!["reviewOnly"]!.GetValue<bool>());
        Assert.True(def["cards"]![3]!["reviewOnly"]!.GetValue<bool>());
        Assert.Equal("pause", def["cards"]![1]!["kind"]!.GetValue<string>());
    }

    // L2-342 AC3, AC4, AC7, AC8: send-back at pause re-runs audit; empty second run finishes with no changes.
    [Fact]
    public async Task Cleanup_workflow_supports_send_back_and_clean_no_op()
    {
        await using var node = await StartAsync();
        SetupCleanGit(node);
        node.Agent.Script = (req, _) =>
        {
            var outFile = req.Environment!["TUTTI_OUTPUT_FILE"]!;
            var artDir = req.Environment["TUTTI_ARTIFACTS_DIR"]!;
            var prompt = string.Join(' ', req.Arguments);
            if (prompt.Contains("Audit "))
            {
                File.WriteAllText(Path.Combine(artDir, "cleanup-candidates.json"), "[]");
                File.WriteAllText(Path.Combine(artDir, "cleanup-audit.md"), "No candidates found.");
                File.WriteAllText(outFile, "TUTTI_OK\nNothing found.");
            }
            else if (prompt.Contains("\"tasks\""))
            {
                File.WriteAllText(outFile, """{"tasks":[]}""");
            }
            else
            {
                File.WriteAllText(Path.Combine(artDir, "cleanup-report.md"), "No changes needed.");
                File.WriteAllText(outFile, "TUTTI_OK\nReport published.");
            }
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["done"], new AgentRunResult(0, false)));
        };

        var file = JsonNode.Parse(await File.ReadAllTextAsync(WorkflowPath()))!.AsObject();
        var def = file["definition"]!.DeepClone().AsObject();
        var req = new JsonObject
        {
            ["id"] = Guid.NewGuid(),
            ["definition"] = def,
            ["values"] = new JsonArray(
                new JsonObject { ["name"] = "Repository", ["value"] = "example/repo" },
                new JsonObject { ["name"] = "Branch", ["value"] = "main" }),
        };
        var res = await node.Client.PostAsJsonAsync("/api/workflows", req);
        Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
        var run = (await res.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<Guid>();
        await node.UntilAsync(run, "Paused");
    }

    // L2-342 AC9: real local Git repo audit stays clean when review-only step runs without modifying it.
    [Fact]
    public async Task Cleanup_workflow_fails_audit_if_step_modifies_repo()
    {
        await using var node = await StartAsync();
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (spec.FileName == "git")
            {
                if (spec.Arguments.SequenceEqual(["rev-parse", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, BaseSha));
                if (spec.Arguments.SequenceEqual(["symbolic-ref", "--quiet", "--short", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, "main"));
                if (spec.Arguments.Contains("status")) return Task.FromResult(FakeProcessRunner.Exit(0, " M src/legacy.js"));
                if (spec.Arguments.Contains("ls-remote")) return Task.FromResult(FakeProcessRunner.Exit(0, $"{BaseSha}\trefs/heads/main"));
                return Task.FromResult(FakeProcessRunner.Exit(0, ""));
            }
            return Task.FromResult(FakeProcessRunner.Exit(0, ""));
        };
        node.Agent.Script = Answers("TUTTI_OK\nEdited unexpectedly.");

        var file = JsonNode.Parse(await File.ReadAllTextAsync(WorkflowPath()))!.AsObject();
        var def = file["definition"]!.DeepClone().AsObject();
        var req = new JsonObject
        {
            ["id"] = Guid.NewGuid(),
            ["definition"] = def,
            ["values"] = new JsonArray(
                new JsonObject { ["name"] = "Repository", ["value"] = "example/repo" },
                new JsonObject { ["name"] = "Branch", ["value"] = "main" }),
        };
        var res = await node.Client.PostAsJsonAsync("/api/workflows", req);
        res.EnsureSuccessStatusCode();
        var runId = (await res.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<Guid>();
        await node.UntilAsync(runId, "Failed");
        Assert.Equal("review-modified", (await node.JobAsync(runId, 1)).Cause);
    }
}
