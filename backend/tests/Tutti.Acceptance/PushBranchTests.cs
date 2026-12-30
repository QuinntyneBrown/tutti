// Traces to: L2-030
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class PushBranchTests
{
    private static readonly string BaseSha = new('1', 40);
    private static readonly string NewSha = new('2', 40);

    /// <summary>Scripts git: clone succeeds, HEAD is <paramref name="after"/> once the agent has run, push exits <paramref name="pushExit"/>.</summary>
    private static async Task<(JobState Job, FakeProcessRunner Git)> Run(string after, int pushExit = 0, bool pushBranch = true, string? pushError = null)
    {
        var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        var agentRan = false;
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
        {
            agentRan = true;
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["done"], new AgentRunResult(0, false)));
        };
        git.Script = (spec, _) => Task.FromResult(string.Join(' ', spec.Arguments) switch
        {
            "rev-parse HEAD" => FakeProcessRunner.Exit(0, agentRan ? after : BaseSha),
            var a when a.StartsWith("push ") => pushExit == 0
                ? FakeProcessRunner.Exit(0)
                : FakeProcessRunner.Exit(pushExit, pushError is null
                    ? ["remote: Permission to example/app.git denied.", "fatal: unable to access 'https://github.com/example/app.git/': The requested URL returned error: 403"]
                    : [pushError]),
            _ => FakeProcessRunner.Exit(0),
        });

        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "t", ["prompt"] = $"p {Guid.NewGuid()}", ["pushBranch"] = pushBranch, ["maxAttempts"] = 1,
            ["repository"] = new JsonObject { ["url"] = "https://github.com/example/app.git", ["ref"] = "main" },
        });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal());
        var job = store.GetJob(id)!;
        await node.DisposeAsync();
        return (job, git);
    }

    // L2-030 AC5: new commits are pushed to tutti/<jobId>, and the result names the branch and head commit.
    [Fact]
    public async Task New_commits_are_pushed_to_the_job_branch()
    {
        var (job, git) = await Run(after: NewSha);

        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Equal($"tutti/{job.JobId}", job.Result?.Branch);
        Assert.Equal(NewSha, job.Result?.HeadCommit);
        var push = git.Runs.Single(r => r.Arguments[0] == "push");
        Assert.Equal(["push", "origin", $"HEAD:refs/heads/tutti/{job.JobId}"], push.Arguments);
        Assert.Equal("0", push.Environment!["GIT_TERMINAL_PROMPT"]);
    }

    [Fact]
    public async Task No_new_commits_means_no_push()
    {
        var (job, git) = await Run(after: BaseSha);

        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Null(job.Result?.Branch);
        Assert.DoesNotContain(git.Runs, r => r.Arguments[0] == "push");
    }

    [Fact]
    public async Task Push_is_skipped_unless_asked()
    {
        var (job, git) = await Run(after: NewSha, pushBranch: false);

        Assert.Null(job.Result?.Branch);
        Assert.DoesNotContain(git.Runs, r => r.Arguments[0] == "push");
    }

    [Fact]
    public async Task Blocked_branch_push_reports_sign_in_without_helper_details()
    {
        // L2-030 AC8, L2-031 AC7
        var (job, _) = await Run(NewSha, pushExit: 128,
            pushError: "fatal: could not read Username for 'https://private.example': terminal prompts disabled");
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.StartsWith("Branch push failed:", job.Result?.Summary);
        Assert.Contains("Sign in to Git on this worker and retry.", job.Result!.Summary);
        Assert.DoesNotContain("private", job.Result.Summary);
        Assert.Equal(NewSha, job.Result.HeadCommit);
    }

    [Fact]
    public async Task Push_failure_fails_the_job()
    {
        var (job, _) = await Run(after: NewSha, pushExit: 128);

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.StartsWith("Branch push failed: git push failed (exit 128):", job.Result?.Summary);
        Assert.Contains("fatal: unable to access", job.Result?.Summary);
        Assert.DoesNotContain("Sign in", job.Result!.Summary);
        Assert.Equal(NewSha, job.Result?.HeadCommit);
    }
}
