// Traces to: L2-338
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Workflows;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class ReviewOnlyJobTests
{
    private const string BaseSha = "1111111111111111111111111111111111111111";
    private const string NewSha = "2222222222222222222222222222222222222222";
    private const string RepoUrl = "https://github.com/example/repo.git";

    // L2-338 AC1: ReviewOnly requires a repository and cannot be combined with PushBranch.
    [Fact]
    public async Task Review_only_requires_repository_and_rejects_push_branch()
    {
        await using var node = await StartAsync();
        var noRepo = new JsonObject { ["id"] = Guid.NewGuid(), ["definition"] = Definition(new JsonObject
        {
            ["id"] = 1, ["title"] = "Review", ["prompt"] = "Review.", ["x"] = 20, ["y"] = 20,
            ["after"] = new JsonArray(), ["reviewOnly"] = true,
        }) };
        var r1 = await node.Client.PostAsJsonAsync("/api/workflows", noRepo);
        Assert.Equal(HttpStatusCode.BadRequest, r1.StatusCode);

        var withPush = new JsonObject { ["id"] = Guid.NewGuid(), ["definition"] = Definition(new JsonObject
        {
            ["id"] = 1, ["title"] = "Review", ["prompt"] = "Review.", ["x"] = 20, ["y"] = 20,
            ["after"] = new JsonArray(), ["reviewOnly"] = true, ["pushBranch"] = true,
            ["repository"] = new JsonObject { ["url"] = RepoUrl, ["ref"] = "main" },
        }) };
        var r2 = await node.Client.PostAsJsonAsync("/api/workflows", withPush);
        Assert.Equal(HttpStatusCode.BadRequest, r2.StatusCode);

        // Template & download preserve reviewOnly.
        var card = new JsonObject
        {
            ["id"] = 1, ["title"] = "Review", ["prompt"] = "Review.", ["x"] = 20, ["y"] = 20,
            ["after"] = new JsonArray(), ["reviewOnly"] = true,
            ["repository"] = new JsonObject { ["url"] = RepoUrl, ["ref"] = "main" },
        };
        var templateId = Guid.NewGuid();
        var saved = await node.Client.PostAsJsonAsync("/api/workflows/templates", new JsonObject
        {
            ["id"] = templateId, ["revision"] = 0, ["definition"] = Definition(card),
        });
        saved.EnsureSuccessStatusCode();
        var loaded = await node.GetAsync($"/api/workflows/templates/{templateId}");
        Assert.True(loaded["definition"]!["cards"]![0]!["reviewOnly"]!.GetValue<bool>());
    }

    // L2-338 AC3, AC5, AC6: modified files fail the review job with review-modified, list files, stop dependents, and keep output/artifacts.
    [Fact]
    public async Task Modified_checkout_fails_review_keeps_report_and_blocks_downstream()
    {
        await using var node = await StartAsync();
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (spec.FileName == "git")
            {
                if (spec.Arguments.Contains("clone")) return Task.FromResult(FakeProcessRunner.Exit(0, ""));
                if (spec.Arguments.SequenceEqual(["rev-parse", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, BaseSha));
                if (spec.Arguments.SequenceEqual(["symbolic-ref", "--quiet", "--short", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, "main"));
                if (spec.Arguments.Contains("status")) return Task.FromResult(FakeProcessRunner.Exit(0, " M src/app.ts\n?? notes.tmp"));
                if (spec.Arguments.Contains("rev-list")) return Task.FromResult(FakeProcessRunner.Exit(0, ""));
                if (spec.Arguments.Contains("ls-remote")) return Task.FromResult(FakeProcessRunner.Exit(0, $"{BaseSha}\trefs/heads/main"));
            }
            return Task.FromResult(FakeProcessRunner.Exit(0, ""));
        };
        node.Agent.Script = (req, _) =>
        {
            File.WriteAllText(req.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\nReview findings");
            File.WriteAllText(Path.Combine(req.Environment["TUTTI_ARTIFACTS_DIR"]!, "review.md"), "findings");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>( (["done"], new AgentRunResult(0, false)) );
        };

        var review = new JsonObject
        {
            ["id"] = 1, ["title"] = "Review", ["prompt"] = "Review code.", ["x"] = 20, ["y"] = 20,
            ["after"] = new JsonArray(), ["reviewOnly"] = true,
            ["repository"] = new JsonObject { ["url"] = RepoUrl, ["ref"] = "main" },
        };
        var after = Card(2, 1);
        var run = await node.RunDefinitionAsync(Definition(review, after));
        await node.UntilAsync(run, "Failed");

        var job = await node.JobAsync(run, 1);
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("review-modified", job.Cause);
        Assert.NotNull(job.Result?.Output);
        Assert.Single(job.Result!.Artifacts!);
        Assert.Contains("src/app.ts", job.Result.Summary);
        Assert.Equal(JobStatus.Cancelled, (await node.JobAsync(run, 2)).Status);
    }

    // L2-338 AC4: remote target branch commit originating from this checkout fails and names the commit; unrelated remote push does not.
    [Fact]
    public async Task Pushed_commit_from_checkout_fails_while_unrelated_remote_push_passes()
    {
        await using var node = await StartAsync();
        var existsLocally = true;
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (spec.FileName == "git")
            {
                if (spec.Arguments.Contains("clone")) return Task.FromResult(FakeProcessRunner.Exit(0, ""));
                if (spec.Arguments.SequenceEqual(["rev-parse", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, BaseSha));
                if (spec.Arguments.SequenceEqual(["symbolic-ref", "--quiet", "--short", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, "main"));
                if (spec.Arguments.Contains("status")) return Task.FromResult(FakeProcessRunner.Exit(0, ""));
                if (spec.Arguments.Contains("rev-list")) return Task.FromResult(FakeProcessRunner.Exit(0, ""));
                if (spec.Arguments.Contains("ls-remote")) return Task.FromResult(FakeProcessRunner.Exit(0, $"{NewSha}\trefs/heads/main"));
                if (spec.Arguments.Contains("cat-file")) return Task.FromResult(FakeProcessRunner.Exit(existsLocally ? 0 : 1, ""));
            }
            return Task.FromResult(FakeProcessRunner.Exit(0, ""));
        };
        node.Agent.Script = Answers("TUTTI_OK\nLooks good");

        var card1 = new JsonObject
        {
            ["id"] = 1, ["title"] = "Review pushed", ["prompt"] = "Review.", ["x"] = 20, ["y"] = 20,
            ["after"] = new JsonArray(), ["reviewOnly"] = true,
            ["repository"] = new JsonObject { ["url"] = RepoUrl, ["ref"] = "main" },
        };
        var pushedRun = await node.RunDefinitionAsync(Definition(card1));
        await node.UntilAsync(pushedRun, "Failed");
        var pushedJob = await node.JobAsync(pushedRun, 1);
        Assert.Equal("review-modified", pushedJob.Cause);
        Assert.Contains(NewSha, pushedJob.Result?.Summary);

        existsLocally = false;
        var cleanRun = await node.RunDefinitionAsync(Definition(card1.DeepClone().AsObject()));
        await node.UntilAsync(cleanRun, "Succeeded");
    }

    // L2-338 AC5: retrying a review-only job starts from a clean checkout instead of reusing the modified one.
    [Fact]
    public async Task Retrying_review_only_job_never_reuses_kept_checkout()
    {
        await using var node = await StartAsync();
        var workspaceRoot = node.Node.Services.GetRequiredService<IWorkspaceProvider>();
        var workspaces = node.Node.Services.GetRequiredService<Tutti.Node.Workspaces.JobWorkspaces>();
        var jobId = Guid.NewGuid();
        var path = await workspaceRoot.CreateAsync(jobId, CancellationToken.None);
        Tutti.Node.Workspaces.JobWorkspaces.WriteRecord(path, new Tutti.Node.Workspaces.CheckoutRecord(RepoUrl, "main", BaseSha, "main"));

        var job = new JobState
        {
            JobId = jobId,
            Draft = new JobDraft { Title = "Review", Prompt = "Check.", Repository = new JobRepository(RepoUrl, "main"), ReviewOnly = true },
            PreviousRun = new PreviousRun(node.Node.Services.GetRequiredService<LocalLedger>().NodeId, "failed"),
        };
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(0, BaseSha));
        var prepared = await workspaces.PrepareAsync(job, CancellationToken.None, job.PreviousRun.Node);
        Assert.Null(prepared.Kept);
    }
}
