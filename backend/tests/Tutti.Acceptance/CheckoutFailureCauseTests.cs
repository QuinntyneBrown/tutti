// Traces to: L2-029, L2-270
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Workspaces;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class CheckoutFailureCauseTests
{
    private static readonly string GitHubToken = "ghp" + "_abcdefghijklmnopqrstuvwxyz0123456789";
    private const string EnvSecret = "super-secret-env-token-99";
    private const string UrlPassword = "hunter2-url-password";
    private const string BasicToken = "dXNlcjpwYXNzMTIzNA==";

    private static JobState Job(JobRepository? repository = null) => new()
    {
        JobId = Guid.NewGuid(),
        Status = JobStatus.Running,
        Draft = new JobDraft { Title = "t", Prompt = "p", Repository = repository },
    };

    private static JsonObject RepoDraft(string url = "https://github.com/acme/repo.git", string? gitRef = "main", int maxAttempts = 3, bool publish = false)
    {
        var draft = new JsonObject
        {
            ["title"] = "Checkout task",
            ["prompt"] = $"Work {Guid.NewGuid()}",
            ["repository"] = new JsonObject { ["url"] = url },
            ["maxAttempts"] = maxAttempts,
        };
        if (gitRef is not null) draft["repository"]!["ref"] = gitRef;
        if (publish) draft["requiredCapabilities"] = new JsonArray("agent:claude", "git:publish");
        return draft;
    }

    private static string LedgerText(TestNode node)
    {
        using var connection = new SqliteConnection($"Data Source={Path.Combine(node.DataDirectory, "tutti.db")};Pooling=false");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT group_concat(body, char(10)) FROM ledger_events;";
        var events = cmd.ExecuteScalar() as string ?? "";
        cmd.CommandText = "SELECT group_concat(state, char(10)) FROM jobs;";
        return events + "\n" + (cmd.ExecuteScalar() as string ?? "");
    }

    // L2-029 AC7, L2-270 AC10: earlier file-specific error survives the trailing generic fatal line and subsequent attempts.
    [Fact]
    public async Task Specific_checkout_error_and_worker_persist_across_retry_and_completion()
    {
        await using var node = new TestNode { RealWorkspaces = true };
        await node.InstallFakeAgentAsync();
        var workerId = node.Services.GetRequiredService<LocalLedger>().NodeId;
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var cloneAttempt = 0;

        git.Script = (spec, _) =>
        {
            if (!spec.Arguments.Contains("clone")) return Task.FromResult(FakeProcessRunner.Exit(0, "ok"));
            var workspace = spec.Arguments[^1];
            if (++cloneAttempt == 1)
            {
                return Task.FromResult(FakeProcessRunner.Exit(128,
                    $"Cloning into '{workspace}'...",
                    $"error: unable to create file {workspace}/apps/very/deep/nested/file.ts: Filename too long",
                    $"error: unable to create file {workspace}/apps/second/file.ts: Filename too long",
                    "fatal: unable to checkout working tree",
                    "warning: Clone succeeded, but checkout failed."));
            }
            return Task.FromResult(FakeProcessRunner.Exit(0));
        };

        var client = await node.CreateSessionClientAsync();
        var post = await client.PostAsJsonAsync("/api/jobs", RepoDraft());
        var id = (await post.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        await TestNode.Eventually(() => store.GetJob(id) is { Status: JobStatus.Queued, AttemptCount: 1 });
        var workspacePath = Path.Combine(node.DataDirectory, "workspaces", id.ToString("N"));

        // Before retry runs: job detail retains sanitized cause, exit code, operation and worker node.
        var queuedDetail = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        var lastAttempt = queuedDetail.GetProperty("lastAttempt");
        Assert.Equal("checkout", lastAttempt.GetProperty("cause").GetString());
        Assert.Equal(128, lastAttempt.GetProperty("exitCode").GetInt32());
        Assert.Equal(workerId, lastAttempt.GetProperty("node").GetGuid());
        var summary = lastAttempt.GetProperty("summary").GetString()!;
        Assert.StartsWith("Repository checkout failed: ", summary);
        Assert.Contains("clone", summary);
        Assert.Contains("exit 128", summary);
        Assert.Contains("apps/very/deep/nested/file.ts", summary);
        Assert.Contains("Filename too long", summary);
        Assert.Contains("fatal: unable to checkout working tree", summary);
        Assert.DoesNotContain(workspacePath, summary);
        Assert.DoesNotContain("apps/second/file.ts", summary);
        Assert.Empty(agent.Runs);

        // Advance past retry delay so Attempt 2 succeeds.
        await TestNode.Eventually(() => store.GetJob(id)!.Status == JobStatus.Succeeded, time, step: TimeSpan.FromSeconds(5));
        Assert.Single(agent.Runs);

        // Checkout retention preserved Attempt 1's directory.
        Assert.Single(Directory.GetDirectories(Path.Combine(node.DataDirectory, "workspaces"), $"{id:N}.attempt-*"));

        // After Attempt 2 finishes, job detail and event history still retain Attempt 1's cause, exit code and worker node.
        var doneDetail = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        var retained = doneDetail.GetProperty("lastAttempt");
        Assert.Equal(summary, retained.GetProperty("summary").GetString());
        Assert.Equal(128, retained.GetProperty("exitCode").GetInt32());
        Assert.Equal(workerId, retained.GetProperty("node").GetGuid());

        var events = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}/events");
        var requeued = events.EnumerateArray().Single(e => e.GetProperty("type").GetString() == "JobRequeued");
        Assert.Equal(workerId, requeued.GetProperty("node").GetGuid());
        var attemptEvent = requeued.GetProperty("attempt");
        Assert.Equal("checkout", attemptEvent.GetProperty("cause").GetString());
        Assert.Equal(128, attemptEvent.GetProperty("exitCode").GetInt32());
        Assert.Equal(workerId, attemptEvent.GetProperty("node").GetGuid());
        Assert.Equal(summary, attemptEvent.GetProperty("summary").GetString());
    }

    // L2-029 AC7: cover long paths, access denied, full disk, missing ref, generic-only and empty output.
    [Fact]
    public async Task Failure_categories_preserve_specific_causes_and_unknown_when_generic()
    {
        await using var node = new TestNode { RealWorkspaces = true };
        var runner = node.Services.GetRequiredService<FakeProcessRunner>();
        var workspaces = node.Services.GetRequiredService<JobWorkspaces>();
        var provider = (WorkspaceProvider)node.Services.GetRequiredService<IWorkspaceProvider>();

        // Long path
        var longPathJob = Job(new JobRepository("https://github.com/acme/repo.git", "main"));
        var longPathRoot = provider.PathFor(longPathJob.JobId);
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(128,
            $"Cloning into '{longPathRoot}'...",
            $"error: unable to create file {longPathRoot}/src/deep/module/item.cs: Filename too long",
            "fatal: unable to checkout working tree"));
        var longPath = await workspaces.PrepareAsync(longPathJob, default);
        Assert.Equal(128, longPath.ExitCode);
        Assert.Contains("git clone failed (exit 128):", longPath.Error);
        Assert.Contains("src/deep/module/item.cs: Filename too long", longPath.Error);
        Assert.Contains("fatal: unable to checkout working tree", longPath.Error);
        Assert.DoesNotContain(longPathRoot, longPath.Error);

        // Access denied with Windows backslash path
        var deniedJob = Job(new JobRepository("https://github.com/acme/repo.git", "main"));
        var deniedRoot = provider.PathFor(deniedJob.JobId);
        var windowsStyleRoot = deniedRoot.Replace('/', '\\');
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(128,
            $"error: unable to create file {windowsStyleRoot}\\bin\\app.dll: Permission denied",
            "fatal: unable to checkout working tree"));
        var denied = await workspaces.PrepareAsync(deniedJob, default);
        Assert.Contains(@"bin\app.dll: Permission denied", denied.Error);
        Assert.Contains("fatal: unable to checkout working tree", denied.Error);
        Assert.DoesNotContain(windowsStyleRoot, denied.Error);
        Assert.DoesNotContain(deniedRoot, denied.Error);

        // Full disk
        var diskJob = Job(new JobRepository("https://github.com/acme/repo.git", "main"));
        var diskRoot = provider.PathFor(diskJob.JobId);
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(128,
            $"error: unable to write file {diskRoot}/data/bundle.bin: No space left on device",
            "fatal: unable to checkout working tree"));
        var disk = await workspaces.PrepareAsync(diskJob, default);
        Assert.Contains("data/bundle.bin: No space left on device", disk.Error);
        Assert.Contains("fatal: unable to checkout working tree", disk.Error);
        Assert.DoesNotContain(diskRoot, disk.Error);

        // Missing ref (no duplication of single fatal line)
        var missingJob = Job(new JobRepository("https://github.com/acme/repo.git", "nope"));
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(128,
            "Cloning into '/w'...",
            "fatal: Remote branch nope not found in upstream origin"));
        var missing = await workspaces.PrepareAsync(missingJob, default);
        Assert.Equal("Repository checkout failed: git clone failed (exit 128): fatal: Remote branch nope not found in upstream origin", missing.Error);

        // Timeout
        var timeoutJob = Job(new JobRepository("https://github.com/acme/repo.git", "main"));
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.TimedOut());
        var timedOut = await workspaces.PrepareAsync(timeoutJob, default);
        Assert.Equal("Repository checkout failed: git clone timed out after 10 minutes", timedOut.Error);

        // Generic-only output must report cause unknown and never infer long path.
        var genericJob = Job(new JobRepository("https://github.com/acme/repo.git", "main"));
        var genericRoot = provider.PathFor(genericJob.JobId);
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(128,
            $"Cloning into '{genericRoot}'...",
            "fatal: unable to checkout working tree",
            "warning: Clone succeeded, but checkout failed."));
        var generic = await workspaces.PrepareAsync(genericJob, default);
        Assert.Equal(128, generic.ExitCode);
        Assert.Contains("cause unknown", generic.Error);
        Assert.Contains("fatal: unable to checkout working tree", generic.Error);
        Assert.DoesNotContain("Filename too long", generic.Error, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("long path", generic.Error, StringComparison.OrdinalIgnoreCase);

        // Empty / noise-only output reports cause unknown with exit code.
        var emptyJob = Job(new JobRepository("https://github.com/acme/repo.git", "main"));
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(1, "   ", "Receiving objects: 100% (10/10), done."));
        var empty = await workspaces.PrepareAsync(emptyJob, default);
        Assert.Equal("Repository checkout failed: git clone failed (exit 1): cause unknown", empty.Error);
        Assert.Equal(1, empty.ExitCode);
    }

    // L2-029 AC7: bounded output and redaction of credentials, URL userinfo, tokens, env secrets and workspace roots.
    [Fact]
    public async Task Checkout_errors_are_bounded_and_redact_secrets_and_workspace_roots()
    {
        await using var node = new TestNode { RealWorkspaces = true };
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeEnvironment>().Variables["MY_API_SECRET"] = EnvSecret;
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        var store = node.Services.GetRequiredService<LedgerStore>();

        git.Script = (spec, _) =>
        {
            if (!spec.Arguments.Contains("clone")) return Task.FromResult(FakeProcessRunner.Exit(0, "ok"));
            var workspace = spec.Arguments[^1];
            var longTail = new string('x', 2000);
            var longFatal = new string('y', 1000);
            return Task.FromResult(FakeProcessRunner.Exit(128,
                $"error: unable to fetch https://alice:{UrlPassword}@github.com/acme/repo.git token={GitHubToken} Basic {BasicToken} env={EnvSecret} path={workspace}/secret/file.txt {longTail}",
                $"fatal: unable to checkout working tree {longFatal}"));
        };

        var client = await node.CreateSessionClientAsync();
        var post = await client.PostAsJsonAsync("/api/jobs", RepoDraft(maxAttempts: 1));
        var id = (await post.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => store.GetJob(id)!.Status == JobStatus.Failed);

        var workspacePath = Path.Combine(node.DataDirectory, "workspaces", id.ToString("N"));
        var jobDetail = await client.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        var summary = jobDetail.GetProperty("result").GetProperty("summary").GetString()!;
        Assert.StartsWith("Repository checkout failed: ", summary);
        var errorBody = summary[JobWorkspaces.CheckoutFailed.Length..];
        Assert.True(errorBody.Length <= 600, $"Expected bounded error <= 600 chars, got {errorBody.Length}: {errorBody}");
        Assert.Contains("[REDACTED]", summary);
        Assert.Contains("secret/file.txt", summary);

        var eventsText = await client.GetStringAsync($"/api/jobs/{id}/events");
        var ledgerText = LedgerText(node);
        var logsText = string.Join("\n", node.Logs.Messages);
        foreach (var surface in new[] { summary, eventsText, ledgerText, logsText })
        {
            Assert.DoesNotContain(UrlPassword, surface);
            Assert.DoesNotContain(GitHubToken, surface);
            Assert.DoesNotContain(BasicToken, surface);
            Assert.DoesNotContain(EnvSecret, surface);
            Assert.DoesNotContain(workspacePath, surface);
        }
    }

    // L2-029 AC4, AC5: publication privacy rules remain intact.
    [Fact]
    public async Task Publication_checkouts_keep_raw_git_errors_private()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var store = node.Services.GetRequiredService<LedgerStore>();

        git.Script = (spec, _) =>
        {
            if (spec.Arguments.Contains("clone"))
                return Task.FromResult(FakeProcessRunner.Exit(128,
                    "error: private helper detail",
                    "fatal: unable to checkout working tree"));
            return Task.FromResult(FakeProcessRunner.Exit(0, "ok"));
        };

        var client = await node.CreateSessionClientAsync();
        var post = await client.PostAsJsonAsync("/api/jobs", RepoDraft(maxAttempts: 1, publish: true));
        var id = (await post.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => store.GetJob(id)!.Status == JobStatus.Failed);

        var job = store.GetJob(id)!;
        Assert.Equal("Repository checkout failed: git clone failed (exit 128).", job.Result!.Summary);
        Assert.Equal(128, job.Result.ExitCode);
        Assert.DoesNotContain("private helper detail", job.Result.Summary);
        Assert.Empty(agent.Runs);
    }

    // L2-029 AC8: the agent must be able to stage files after checkout.
    [Theory]
    [InlineData("main")]
    [InlineData("0123456789012345678901234567890123456789")]
    public async Task Windows_workspace_enables_long_paths_for_the_agent(string gitRef)
    {
        await using var node = new TestNode();
        var runner = node.Services.GetRequiredService<FakeProcessRunner>();
        var workspaces = node.Services.GetRequiredService<JobWorkspaces>().ForPublication(true);
        runner.Script = (spec, _) => Task.FromResult(spec.Arguments.Contains("--local")
            ? FakeProcessRunner.Exit(1, "private diagnostic")
            : FakeProcessRunner.Exit(0));

        var failed = await workspaces.PrepareAsync(Job(new JobRepository("https://github.com/acme/repo.git", gitRef)), default);
        Assert.False(failed.Succeeded);
        Assert.Contains("git config failed", failed.Error);
        Assert.DoesNotContain("private diagnostic", failed.Error);
        Assert.Equal("config --local core.longpaths true", string.Join(' ', runner.Runs.Last().Arguments));
    }

    // L2-029 AC8: invocation-scoped override during initial checkout.
    [Fact]
    public async Task Windows_longpaths_override_is_invocation_scoped_for_clone_and_checkout()
    {
        await using var node = new TestNode();
        var env = node.Services.GetRequiredService<FakeEnvironment>();
        var runner = node.Services.GetRequiredService<FakeProcessRunner>();
        var workspaces = node.Services.GetRequiredService<JobWorkspaces>();
        var sha = new string('b', 40);

        env.IsWindows = true;
        runner.Script = (spec, _) => Task.FromResult(
            spec.Arguments.Contains("clone")
                ? FakeProcessRunner.Exit(128, "error: boom", "fatal: unable to checkout working tree")
                : FakeProcessRunner.Exit(0));

        // Windows branch clone prepends -c core.longpaths=true and reports operation "clone" (not "-c").
        var branchFail = await workspaces.PrepareAsync(Job(new JobRepository("https://github.com/acme/repo.git", "main")), default);
        Assert.False(branchFail.Succeeded);
        Assert.Contains("git clone failed (exit 128):", branchFail.Error);
        Assert.DoesNotContain("git -c failed", branchFail.Error);
        var cloneRun = runner.Runs.Single(r => r.Arguments.Contains("clone"));
        Assert.Equal(["-c", "core.longpaths=true", "clone", "--depth", "1", "--no-tags", "--branch", "main", "--", "https://github.com/acme/repo.git", cloneRun.Arguments[^1]], cloneRun.Arguments);

        // Windows detached commit checkout applies -c core.longpaths=true ONLY to checkout.
        runner.Runs.Clear();
        runner.Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(0));
        var commitOk = await workspaces.PrepareAsync(Job(new JobRepository("https://github.com/acme/repo.git", sha)), default);
        Assert.True(commitOk.Succeeded);
        Assert.Equal(
            [
                "init --quiet",
                "remote add origin https://github.com/acme/repo.git",
                $"fetch --depth 1 origin {sha}",
                "-c core.longpaths=true checkout --quiet --detach FETCH_HEAD",
            ],
            runner.Runs.Select(r => string.Join(' ', r.Arguments)).Take(4));
        Assert.DoesNotContain(runner.Runs, r => r.Arguments.Contains("--global"));

        // Non-Windows leaves clone and checkout without -c core.longpaths=true.
        env.IsWindows = false;
        runner.Runs.Clear();
        await workspaces.PrepareAsync(Job(new JobRepository("https://github.com/acme/repo.git", "main")), default);
        Assert.DoesNotContain("core.longpaths=true", runner.Runs.Single(r => r.Arguments.Contains("clone")).Arguments);

        runner.Runs.Clear();
        await workspaces.PrepareAsync(Job(new JobRepository("https://github.com/acme/repo.git", sha)), default);
        Assert.DoesNotContain(runner.Runs, r => r.Arguments.Contains("core.longpaths=true"));
    }

    // L2-029 AC2, L2-270 AC1: retry limit and no-agent-on-failure preserved.
    [Fact]
    public async Task Repeated_checkout_failures_respect_max_attempts_and_never_start_agent()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var store = node.Services.GetRequiredService<LedgerStore>();

        git.Script = (spec, _) => Task.FromResult(
            spec.Arguments.Contains("clone")
                ? FakeProcessRunner.Exit(128, "error: disk error", "fatal: unable to checkout working tree")
                : FakeProcessRunner.Exit(0));

        var client = await node.CreateSessionClientAsync();
        var post = await client.PostAsJsonAsync("/api/jobs", RepoDraft(maxAttempts: 2));
        var id = (await post.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        await TestNode.Eventually(() => store.GetJob(id)!.Status == JobStatus.Failed, time, step: TimeSpan.FromSeconds(5));
        var job = store.GetJob(id)!;
        Assert.Equal(2, job.AttemptCount);
        Assert.Equal(FailureCauses.Checkout, job.Cause);
        Assert.Equal(128, job.Result!.ExitCode);
        Assert.Contains("disk error", job.Result.Summary);
        Assert.Empty(agent.Runs);
    }
}
