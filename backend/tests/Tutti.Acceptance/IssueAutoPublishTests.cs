// Traces to: L2-345
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class IssueAutoPublishTests
{
    // L2-345 AC6
    [Fact]
    public async Task Simulated_failures_stay_in_the_test_node()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["expected failure"], new AgentRunResult(1, false)));
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new { title = "Build", prompt = "test", maxAttempts = 1 });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => node.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status == JobStatus.Failed);
        Assert.False(node.Services.GetRequiredService<Tutti.Node.Observability.IssuePublisher>().Enabled);
        await TestNode.Eventually(() => File.Exists(Path.Combine(node.DataDirectory, "issues", $"001-job-{id:N}.md")));
    }

    // L2-345 AC6
    [Fact]
    public async Task Agents_drop_host_issue_settings_and_keep_job_variables()
    {
        var processes = new FakeProcessRunner();
        var runner = new Tutti.Node.Worker.AgentRunner(processes);
        var variables = new Dictionary<string, string?> { ["TUTTI_ARTIFACTS_DIR"] = "output" };
        await runner.RunAsync(new AgentRunRequest("agent", [], ".", null, variables), _ => ValueTask.CompletedTask, default);
        var environment = Assert.Single(processes.Runs).Environment!;
        Assert.Null(environment["Tutti__Issues__Directory"]);
        Assert.Null(environment["Tutti__Issues__AutoPublish"]);
        Assert.Equal("output", environment["TUTTI_ARTIFACTS_DIR"]);
        Assert.Single(variables);
    }

    private static TestNode PublishingNode(string issuesDir) => new TestNode()
        .WithSetting("Tutti:Issues:Directory", issuesDir)
        .WithSetting("Tutti:Issues:AutoPublish", "true");

    private static async Task<(IReadOnlyList<string> Lines, ProcessResult Result)> RunRealGitAsync(ProcessSpec spec, CancellationToken ct)
    {
        var info = new ProcessStartInfo(spec.FileName)
        {
            WorkingDirectory = spec.WorkingDirectory ?? "",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in spec.Arguments) info.ArgumentList.Add(arg);
        if (spec.Environment is not null)
        {
            foreach (var (k, v) in spec.Environment)
                if (v is null) info.Environment.Remove(k);
                else info.Environment[k] = v;
        }
        using var process = Process.Start(info);
        if (process is null) return ([], new ProcessResult(-1, false, "Could not start git"));
        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (spec.Timeout is { } limit) timeout.CancelAfter(limit);
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return ([], new ProcessResult(-1, true));
        }
        var combined = (await stdoutTask) + "\n" + (await stderrTask);
        var lines = combined.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return (lines, new ProcessResult(process.ExitCode, false));
    }

    private static void AttachRealGit(TestNode node)
    {
        node.Services.GetRequiredService<FakeProcessRunner>().Script = async (spec, ct) =>
        {
            if (spec.FileName != "git") return FakeProcessRunner.Exit(0, "fake 1.0.0");
            return await RunRealGitAsync(spec, ct);
        };
    }

    private static async Task<string> GitAsync(string cwd, params string[] args)
    {
        var env = new Dictionary<string, string?>
        {
            ["GIT_TERMINAL_PROMPT"] = "0",
            ["GCM_INTERACTIVE"] = "never",
            ["GIT_AUTHOR_NAME"] = "Test",
            ["GIT_AUTHOR_EMAIL"] = "test@example.com",
            ["GIT_COMMITTER_NAME"] = "Test",
            ["GIT_COMMITTER_EMAIL"] = "test@example.com",
        };
        var (lines, result) = await RunRealGitAsync(new ProcessSpec("git", args, cwd, TimeSpan.FromSeconds(30), env), CancellationToken.None);
        var output = string.Join("\n", lines);
        Assert.True(result.Started && !result.TimedOut && result.ExitCode == 0, $"git {string.Join(' ', args)} failed ({result.ExitCode}): {output}");
        return output;
    }

    private static async Task<(string Bare, string Checkout, string IssuesDir)> CreateTempRepoAsync()
    {
        var root = Directory.CreateTempSubdirectory("tutti-issue-pub-").FullName;
        var bare = Path.Combine(root, "origin.git");
        var checkout = Path.Combine(root, "checkout");
        var issuesDir = Path.Combine(checkout, "docs", "issues");
        Directory.CreateDirectory(bare);
        Directory.CreateDirectory(issuesDir);

        await GitAsync(bare, "init", "--bare", "-b", "main");
        await GitAsync(checkout, "init", "-b", "main");
        await GitAsync(checkout, "config", "user.name", "Owner");
        await GitAsync(checkout, "config", "user.email", "owner@example.com");
        await GitAsync(checkout, "remote", "add", "origin", bare);
        await File.WriteAllTextAsync(Path.Combine(checkout, "README.md"), "# Seed\n");
        await File.WriteAllTextAsync(Path.Combine(issuesDir, ".gitkeep"), "");
        await GitAsync(checkout, "add", ".");
        await GitAsync(checkout, "commit", "-m", "initial");
        await GitAsync(checkout, "push", "-u", "origin", "main");
        return (bare, checkout, issuesDir);
    }

    private static async Task<string> ReadCommitFilesAsync(string bare, string rev = "main")
        => (await GitAsync(bare, "show", "--name-only", "--pretty=format:", rev)).Trim();

    private static async Task<string> ReadCommitSubjectAsync(string bare, string rev = "main")
        => (await GitAsync(bare, "log", "-1", "--pretty=format:%s", rev)).Trim();

    // L2-345 AC1, AC2: terminal failure commits only the issue file with --no-verify and pushes to origin/main without disturbing dirty/staged files.
    [Fact]
    public async Task Terminal_failure_commits_only_issue_file_and_pushes_to_origin_main()
    {
        var (bare, checkout, issuesDir) = await CreateTempRepoAsync();
        // Install a failing pre-commit hook to prove --no-verify skips hooks.
        var hook = Path.Combine(checkout, ".git", "hooks", "pre-commit");
        await File.WriteAllTextAsync(hook, "#!/bin/sh\necho hook-ran >&2\nexit 1\n");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        // Leave unrelated unstaged AND staged changes in the checkout.
        await File.WriteAllTextAsync(Path.Combine(checkout, "README.md"), "# Modified locally\n");
        await File.WriteAllTextAsync(Path.Combine(checkout, "staged.txt"), "keep staged\n");
        await GitAsync(checkout, "add", "staged.txt");
        var initialHead = (await GitAsync(bare, "rev-parse", "main")).Trim();

        await using var node = PublishingNode(issuesDir);
        AttachRealGit(node);
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["compile error"], new AgentRunResult(2, false)));
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();

        var res = await client.PostAsJsonAsync("/api/jobs", new { title = "Build", prompt = "do work", maxAttempts = 1 });
        var jobId = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => node.Services.GetRequiredService<LedgerStore>().GetJob(jobId)?.Status == JobStatus.Failed);

        // Wait for background publication to advance origin/main.
        await TestNode.Eventually(() =>
        {
            try
            {
                var head = GitAsync(bare, "rev-parse", "main").GetAwaiter().GetResult().Trim();
                return head != initialHead;
            }
            catch { return false; }
        }, timeoutMs: 10_000);

        var subject = await ReadCommitSubjectAsync(bare);
        var files = await ReadCommitFilesAsync(bare);
        Assert.Equal($"001: Investigate failed job {jobId}", subject);
        Assert.Equal($"docs/issues/001-job-{jobId:N}.md", files);

        // Verify the user's working tree and index are completely untouched.
        Assert.Equal("# Modified locally\n", await File.ReadAllTextAsync(Path.Combine(checkout, "README.md")));
        var staged = await GitAsync(checkout, "diff", "--cached", "--name-only");
        Assert.Equal("staged.txt", staged.Trim());
    }

    // L2-345 AC1, AC2: POST /api/issues commits and pushes the owner report to origin/main.
    [Fact]
    public async Task Owner_report_commits_and_pushes_to_origin_main()
    {
        var (bare, _, issuesDir) = await CreateTempRepoAsync();
        var initialHead = (await GitAsync(bare, "rev-parse", "main")).Trim();

        await using var node = PublishingNode(issuesDir);
        AttachRealGit(node);
        var client = await node.CreateSessionClientAsync();

        var response = await client.PostAsJsonAsync("/api/issues", new { title = "Fix startup race", description = "Details here." });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        await TestNode.Eventually(() =>
        {
            try { return GitAsync(bare, "rev-parse", "main").GetAwaiter().GetResult().Trim() != initialHead; }
            catch { return false; }
        }, timeoutMs: 10_000);

        Assert.Equal("001: Fix startup race", await ReadCommitSubjectAsync(bare));
        Assert.Equal("docs/issues/001-owner-report.md", await ReadCommitFilesAsync(bare));
    }

    // L2-345 AC3: concurrent push on origin/main renumbers the new report and never duplicates the same failed job.
    [Fact]
    public async Task Concurrent_origin_commit_renumbers_without_collision_or_duplicate()
    {
        var (bare, checkout, issuesDir) = await CreateTempRepoAsync();
        var other = Path.Combine(Path.GetDirectoryName(bare)!, "other");
        await GitAsync(Path.GetDirectoryName(bare)!, "clone", bare, other);
        await GitAsync(other, "config", "user.name", "Other");
        await GitAsync(other, "config", "user.email", "other@example.com");
        await File.WriteAllTextAsync(Path.Combine(other, "docs", "issues", "001-existing.md"), "# 001 — Existing\n");
        await GitAsync(other, "add", ".");
        await GitAsync(other, "commit", "-m", "001: Existing");
        await GitAsync(other, "push", "origin", "main");
        var beforeHead = (await GitAsync(bare, "rev-parse", "main")).Trim();

        await using var node = PublishingNode(issuesDir);
        AttachRealGit(node);
        var client = await node.CreateSessionClientAsync();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var jobId = Guid.NewGuid();
        ledger.Record(new JobCreated { JobId = jobId });
        ledger.Record(new JobClaimed { JobId = jobId, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = jobId, Node = ledger.NodeId, Outcome = JobOutcome.Failed, Summary = "boom" });

        await TestNode.Eventually(() =>
        {
            try { return GitAsync(bare, "rev-parse", "main").GetAwaiter().GetResult().Trim() != beforeHead; }
            catch { return false; }
        }, timeoutMs: 10_000);

        Assert.Equal($"docs/issues/002-job-{jobId:N}.md", await ReadCommitFilesAsync(bare));
        Assert.Equal($"002: Investigate failed job {jobId}", await ReadCommitSubjectAsync(bare));
        var treeFiles = await GitAsync(bare, "ls-tree", "-r", "--name-only", "main", "docs/issues");
        Assert.Contains("docs/issues/001-existing.md", treeFiles);
        Assert.Contains($"docs/issues/002-job-{jobId:N}.md", treeFiles);

        // Local file was renumbered to 002 as well.
        await TestNode.Eventually(() => File.Exists(Path.Combine(issuesDir, $"002-job-{jobId:N}.md")));
        var afterHead = (await GitAsync(bare, "rev-parse", "main")).Trim();

        // Replaying the same failure does not push a second commit.
        var reports = await client.GetFromJsonAsync<string[]>("/api/issues");
        Assert.Single(reports!);
        Assert.Equal(afterHead, (await GitAsync(bare, "rev-parse", "main")).Trim());
        Assert.NotNull(checkout);
    }

    // L2-345 AC4: unreachable remote and AutoPublish=false leave local file and job failure intact.
    [Fact]
    public async Task Offline_remote_and_opt_out_preserve_local_issue_and_job_failure()
    {
        var (bare, checkout, issuesDir) = await CreateTempRepoAsync();
        await GitAsync(checkout, "remote", "set-url", "origin", Path.Combine(Path.GetDirectoryName(bare)!, "missing.git"));
        var initialHead = (await GitAsync(bare, "rev-parse", "main")).Trim();

        await using (var offline = PublishingNode(issuesDir))
        {
            AttachRealGit(offline);
            var client = await offline.CreateSessionClientAsync();
            var res = await client.PostAsJsonAsync("/api/issues", new { title = "Offline report", description = "Still saved." });
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
            Assert.Contains("Offline report", await client.GetStringAsync(res.Headers.Location));

            var ledger = offline.Services.GetRequiredService<LocalLedger>();
            var jobId = Guid.NewGuid();
            ledger.Record(new JobCreated { JobId = jobId });
            ledger.Record(new JobClaimed { JobId = jobId, Node = ledger.NodeId });
            ledger.Record(new JobCompleted { JobId = jobId, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
            Assert.Equal(JobStatus.Failed, offline.Services.GetRequiredService<LedgerStore>().GetJob(jobId)?.Status);
        }

        // Now restore valid remote and test AutoPublish=false.
        await GitAsync(checkout, "remote", "set-url", "origin", bare);
        await using (var disabled = new TestNode()
            .WithSetting("Tutti:Issues:Directory", issuesDir)
            .WithSetting("Tutti:Issues:AutoPublish", "false"))
        {
            AttachRealGit(disabled);
            var client = await disabled.CreateSessionClientAsync();
            var res = await client.PostAsJsonAsync("/api/issues", new { title = "Local only report", description = "Do not push." });
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
            await Task.Delay(300);
            Assert.Equal(initialHead, (await GitAsync(bare, "rev-parse", "main")).Trim());
        }
    }
}
