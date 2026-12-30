using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Node.Worker;
using Tutti.Node.Workspaces;

namespace Tutti.Integration;

public class WorkspaceCheckoutTests
{
    private static JobWorkspaces Workspaces() =>
        new(new WorkspaceProvider(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-data-").FullName)), GitFixture.Runner);

    private static JobState Job(string url, string? gitRef) => new()
    {
        JobId = Guid.NewGuid(),
        Draft = new JobDraft { Title = "t", Prompt = "p", Repository = new JobRepository(url, gitRef) },
    };

    // L2-030 AC9. A stale local tracking ref must not stand in for the supplied remote.
    [IntegrationFact]
    public async Task Implementation_verifies_the_fetched_branch_even_after_another_push()
    {
        var repo = await GitFixture.CreateAsync();
        var workspaces = Workspaces();
        var job = Job(new Uri(repo.Bare).AbsoluteUri, "main");
        var workspace = await workspaces.PrepareAsync(job, default);
        var path = workspace.Path!;
        Task<BranchPush> Verify() => workspaces.VerifyImplementationAsync(workspace, job.Draft.Repository, "main", null, default);
        Assert.NotNull((await Verify()).Error);
        File.WriteAllText(Path.Combine(path, "README.md"), "implementation");
        await GitFixture.Git(path, "commit", "-am", "implementation");
        var head = await GitFixture.Git(path, "rev-parse", "HEAD");
        await GitFixture.Git(path, "update-ref", "refs/remotes/origin/main", head);
        Assert.NotNull((await Verify()).Error);
        await GitFixture.Git(path, "push", "origin", "main");
        Assert.Equal(head, (await Verify()).HeadCommit);
        var next = await workspaces.PrepareAsync(Job(repo.Bare, "main"), default);
        File.WriteAllText(Path.Combine(next.Path!, "README.md"), "follow-up");
        await GitFixture.Git(next.Path, "commit", "-am", "follow-up");
        await GitFixture.Git(next.Path, "push", "origin", "main");
        await GitFixture.Git(path, "remote", "set-url", "origin", Path.Combine(path, "missing"));
        Assert.Equal(head, (await Verify()).HeadCommit);
    }

    // L2-030 AC9. Git leaves read-only packs in the temporary folder, which Windows refuses to delete.
    [IntegrationFact]
    public async Task Verifying_a_receipt_removes_its_temporary_folder_with_read_only_packs()
    {
        var repo = await GitFixture.CreateAsync();
        const string url = "https://github.com/example/read-only-packs";
        var runner = new GitHubStandIn(GitFixture.Runner, url, new Uri(repo.Bare).AbsoluteUri);
        var workspaces = new JobWorkspaces(new WorkspaceProvider(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-data-").FullName)), runner);
        var head = await GitFixture.Git(repo.Bare, "rev-parse", "main");
        var evidence = System.Text.Json.JsonSerializer.SerializeToElement(new
        {
            checkpoints = new[] { new { repository = url, branch = "main", commit = head, action = "pushed" } },
        });
        var workspace = new PreparedWorkspace(Directory.CreateTempSubdirectory("tutti-work-").FullName, null);

        var push = await workspaces.VerifyImplementationAsync(workspace, null, null, evidence, default);

        Assert.Null(push.Error);
        Assert.Equal(head, push.HeadCommit);
        Assert.True(runner.SawReadOnlyPack);
        Assert.False(Directory.Exists(runner.Scratch));
    }

    /// <summary>Runs the real git, with a local repository in place of a GitHub address and every fetch kept as a pack.</summary>
    private sealed class GitHubStandIn(IProcessRunner inner, string url, string local) : IProcessRunner
    {
        public string? Scratch { get; private set; }
        public bool SawReadOnlyPack { get; private set; }

        public async Task<ProcessResult> RunAsync(ProcessSpec spec, Func<string, ValueTask> onLine, CancellationToken cancellationToken)
        {
            var result = await inner.RunAsync(spec with
            {
                Arguments = ["-c", $"url.{local}.insteadOf={url}", "-c", "fetch.unpackLimit=1", .. spec.Arguments],
            }, onLine, cancellationToken);
            Scratch = spec.WorkingDirectory;
            var packs = Path.Combine(Scratch!, "objects", "pack");
            SawReadOnlyPack |= Directory.Exists(packs) && Directory.EnumerateFiles(packs, "*.pack")
                .Any(file => File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly));
            return result;
        }
    }

    // L2-270 AC5. The first attempt published, then failed: the next one starts from the tip and needs no second commit.
    [IntegrationFact]
    public async Task A_retried_publication_continues_from_the_commit_it_already_published()
    {
        var repo = await GitFixture.CreateAsync();
        var workspaces = Workspaces();
        var job = Job(new Uri(repo.Bare).AbsoluteUri, "main");
        var first = await workspaces.PrepareAsync(job, default);
        Assert.Null(await workspaces.PublishedHeadAsync(first.Path!, job.Draft.Repository!.Url, first.BaseCommit!, default));
        File.WriteAllText(Path.Combine(first.Path!, "README.md"), "implementation");
        await GitFixture.Git(first.Path, "commit", "-am", "implementation");
        Assert.Null(await workspaces.PublishedHeadAsync(first.Path!, job.Draft.Repository.Url, first.BaseCommit!, default));
        await GitFixture.Git(first.Path, "push", "origin", "main");
        var published = await workspaces.PublishedHeadAsync(first.Path!, job.Draft.Repository.Url, first.BaseCommit!, default);
        Assert.NotNull(published);

        var fresh = await workspaces.PrepareAsync(job with { JobId = Guid.NewGuid() }, default);
        Assert.Equal(published, fresh.BaseCommit);
        Assert.NotNull((await workspaces.VerifyImplementationAsync(fresh, job.Draft.Repository, "main", null, default)).Error);
        var next = await workspaces.ContinueFromAsync(fresh, first.BaseCommit!, published!, default);
        Assert.Equal(first.BaseCommit, next.BaseCommit);
        Assert.Equal(published, (await workspaces.VerifyImplementationAsync(next, job.Draft.Repository, "main", null, default)).HeadCommit);
    }

    // L2-278 AC5: the push went through, but the computer stopped before it could say so. The next try has nothing to commit.
    [IntegrationFact]
    public async Task A_merge_that_an_earlier_try_pushed_is_found_by_its_mark()
    {
        var repo = await GitFixture.CreateAsync();
        var workspaces = Workspaces();
        var job = Job(new Uri(repo.Bare).AbsoluteUri, "main");
        var first = await workspaces.PrepareAsync(job, default);
        File.WriteAllText(Path.Combine(first.Path!, "README.md"), "the change");
        await GitFixture.Git(first.Path, "commit", "-am", "Merge issue 4\n\nTutti-Change: 4f2c");
        await GitFixture.Git(first.Path, "push", "origin", "main");
        var merged = await GitFixture.Git(first.Path, "rev-parse", "HEAD");
        File.WriteAllText(Path.Combine(first.Path!, "README.md"), "another change");
        await GitFixture.Git(first.Path, "commit", "-am", "Something else");
        await GitFixture.Git(first.Path, "push", "origin", "main");

        var fresh = await workspaces.PrepareAsync(job with { JobId = Guid.NewGuid() }, default);
        Task<BranchPush> Verify(string? mark) => workspaces.VerifyImplementationAsync(fresh, job.Draft.Repository, "main", null, default, mark);
        Assert.Equal(merged, (await Verify("Tutti-Change: 4f2c")).HeadCommit);
        Assert.NotNull((await Verify("Tutti-Change: 9999")).Error);
        Assert.NotNull((await Verify(null)).Error);
    }

    // L2-029 AC1 with real git: a fresh clone at the requested branch.
    [IntegrationFact]
    public async Task Clones_a_branch_from_a_bare_repository()
    {
        var repo = await GitFixture.CreateAsync();
        var prepared = await Workspaces().PrepareAsync(Job(repo.Bare, "feature"), CancellationToken.None);

        Assert.True(prepared.Succeeded, prepared.Error);
        Assert.Equal("feature", File.ReadAllText(Path.Combine(prepared.Path!, "README.md")));
    }

    [IntegrationFact]
    public async Task Checks_out_a_commit()
    {
        var repo = await GitFixture.CreateAsync();
        var prepared = await Workspaces().PrepareAsync(Job(repo.Bare, repo.FeatureCommit), CancellationToken.None);

        Assert.True(prepared.Succeeded, prepared.Error);
        Assert.Equal(repo.FeatureCommit, (await GitFixture.Git(prepared.Path, "rev-parse", "HEAD")).Trim());
    }

    // L2-029 AC6. A retry must not erase unpublished commits or expose them to the next agent.
    [IntegrationFact]
    public async Task Saved_checkout_keeps_unpublished_commit_and_dirty_files_after_retry()
    {
        var repo = await GitFixture.CreateAsync();
        var workspaces = Workspaces();
        var job = Job(repo.Bare, "main");
        var first = await workspaces.PrepareAsync(job, default);
        Assert.True(first.Succeeded, first.Error);
        var path = first.Path!;
        File.WriteAllText(Path.Combine(path, "README.md"), "worker edit");
        await GitFixture.Git(path, "commit", "-am", "worker checkpoint");
        var commit = await GitFixture.Git(path, "rev-parse", "HEAD");
        File.WriteAllText(Path.Combine(path, "draft.txt"), "unpublished");

        var retry = await workspaces.PrepareAsync(job, default);
        Assert.True(retry.Succeeded, retry.Error);
        Assert.Equal(first.BaseCommit, retry.BaseCommit);
        Assert.Empty(await GitFixture.Git(retry.Path, "status", "--porcelain"));
        var saved = Assert.Single(Directory.GetDirectories(Path.GetDirectoryName(path)!, $"{job.JobId:N}.attempt-*"));
        Assert.Equal(commit, await GitFixture.Git(saved, "rev-parse", "HEAD"));
        Assert.Equal("unpublished", File.ReadAllText(Path.Combine(saved, "draft.txt")));
        await GitFixture.Git(saved, "push", "origin", "main");
        Assert.Equal(commit, await GitFixture.Git(repo.Bare, "rev-parse", "main"));
    }

    // L2-030 AC7. A concurrent push must not make the access check fail or replace the other worker's commit.
    [IntegrationFact]
    public async Task Publication_checks_the_fetched_tip_before_rebase_and_normal_push()
    {
        var repo = await GitFixture.CreateAsync();
        var workspaces = Workspaces();
        async Task<string> Checkout()
        {
            var result = await workspaces.PrepareAsync(Job(repo.Bare, "main"), CancellationToken.None);
            Assert.True(result.Succeeded, result.Error);
            await GitFixture.Git(result.Path, "config", "user.name", "Worker");
            await GitFixture.Git(result.Path, "config", "user.email", "worker@example.invalid");
            return result.Path!;
        }
        var first = await Checkout();
        var second = await Checkout();
        File.WriteAllText(Path.Combine(first, "first.txt"), "concurrent change");
        await GitFixture.Git(first, "add", "first.txt");
        await GitFixture.Git(first, "commit", "-m", "first");
        await GitFixture.Git(first, "push", "origin", "main");
        var tip = await GitFixture.Git(first, "rev-parse", "HEAD");

        Assert.Null(await workspaces.CheckPublicationAsync(second, CancellationToken.None));
        Assert.Equal(tip, await GitFixture.Git(repo.Bare, "rev-parse", "main"));
        Assert.Equal(tip, await GitFixture.Git(second, "rev-parse", "origin/main"));
        Assert.NotEqual(tip, await GitFixture.Git(second, "rev-parse", "HEAD"));
        File.WriteAllText(Path.Combine(second, "second.txt"), "worker change");
        await GitFixture.Git(second, "add", "second.txt");
        await GitFixture.Git(second, "commit", "-m", "second");
        await GitFixture.Git(second, "fetch", "origin", "main");
        await GitFixture.Git(second, "rebase", "origin/main");
        await GitFixture.Git(second, "push", "origin", "main");
        Assert.Equal(await GitFixture.Git(second, "rev-parse", "HEAD"), await GitFixture.Git(repo.Bare, "rev-parse", "main"));
        Assert.Equal(tip, await GitFixture.Git(repo.Bare, "rev-parse", "main^"));

        await GitFixture.Git(second, "remote", "set-url", "--push", "origin", Path.Combine(second, "missing.git"));
        Assert.Contains("push dry run failed", await workspaces.CheckPublicationAsync(second, CancellationToken.None));
    }

    // L2-096 AC2. Both a previous attempt and the current outbox stay out of git add.
    [IntegrationFact]
    public async Task Published_artifacts_are_excluded_from_git_across_attempts()
    {
        var repo = await GitFixture.CreateAsync();
        var checkout = await Workspaces().PrepareAsync(Job(repo.Bare, "main"), CancellationToken.None);
        var root = checkout.Path!;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            JobOutputReader.Prepare(root);
            File.WriteAllText(JobOutputReader.PathIn(root), "answer");
            var dir = Directory.CreateDirectory(Path.Combine(root, $".tutti-artifacts-{Guid.NewGuid():N}"));
            File.WriteAllText(Path.Combine(dir.FullName, "summary.csv"), "private report");
        }
        File.WriteAllText(Path.Combine(root, "changes.md"), "changes");
        await GitFixture.Git(root, "add", ".");
        Assert.Equal("changes.md", (await GitFixture.Git(root, "diff", "--cached", "--name-only")).Trim());
    }

    // L2-029 AC2 with real git: a missing ref is a checkout failure.
    [IntegrationFact]
    public async Task Missing_ref_fails_the_checkout()
    {
        var repo = await GitFixture.CreateAsync();
        var prepared = await Workspaces().PrepareAsync(Job(repo.Bare, "no-such-branch"), CancellationToken.None);

        Assert.StartsWith("Repository checkout failed: ", prepared.Error);
        Assert.Contains("git clone failed (exit 128):", prepared.Error);
        Assert.Equal(128, prepared.ExitCode);
        Assert.Null(JobWorkspaces.ReadRecord(prepared.Path!));
    }

    // L2-029 AC7, AC8: branch & commit checkouts preserve HEAD, isolation, global config and checkout diagnostics.
    [IntegrationFact]
    public async Task Branch_and_commit_checkouts_preserve_head_isolation_and_global_config()
    {
        var before = await ReadGlobalLongPathsAsync();
        var repo = await GitFixture.CreateAsync();
        var workspaces = Workspaces();

        var branch = await workspaces.PrepareAsync(Job(repo.Bare, "feature"), CancellationToken.None);
        var commit = await workspaces.PrepareAsync(Job(repo.Bare, repo.FeatureCommit), CancellationToken.None);
        var failed = await workspaces.PrepareAsync(Job(repo.Bare, "does-not-exist"), CancellationToken.None);

        Assert.True(branch.Succeeded, branch.Error);
        Assert.True(commit.Succeeded, commit.Error);
        Assert.NotEqual(branch.Path, commit.Path);
        Assert.Equal(repo.FeatureCommit, (await GitFixture.Git(branch.Path, "rev-parse", "HEAD")).Trim());
        Assert.Equal(repo.FeatureCommit, (await GitFixture.Git(commit.Path, "rev-parse", "HEAD")).Trim());
        Assert.False(failed.Succeeded);
        Assert.Contains("git clone failed (exit ", failed.Error);
        Assert.NotNull(failed.ExitCode);
        Assert.Null(JobWorkspaces.ReadRecord(failed.Path!));
        Assert.Equal(before, await ReadGlobalLongPathsAsync());
    }

    // L2-029 AC8: on Windows, invocation-scoped core.longpaths=true rescues paths past MAX_PATH for both clone and checkout.
    [IntegrationFact]
    public async Task Windows_long_path_checkouts_succeed_without_changing_global_git_config()
    {
        if (!OperatingSystem.IsWindows()) return;

        var before = await ReadGlobalLongPathsAsync();
        var bare = Directory.CreateTempSubdirectory("tutti-long-bare-").FullName;
        var seed = Directory.CreateTempSubdirectory("tutti-long-seed-").FullName;
        await GitFixture.Git(bare, "init", "--bare", "--quiet", "--initial-branch=main");
        await GitFixture.Git(seed, "-c", "core.longpaths=true", "clone", "--quiet", bare, ".");
        await GitFixture.Git(seed, "checkout", "--quiet", "-b", "main");

        var deepRelative = Path.Combine(
            "apps",
            new string('a', 55),
            new string('b', 55),
            new string('c', 55),
            new string('d', 55),
            "long-file.txt");
        var deepFile = Path.Combine(@"\\?\" + seed, deepRelative);
        Directory.CreateDirectory(Path.GetDirectoryName(deepFile)!);
        File.WriteAllText(deepFile, "long-path-content");
        await GitFixture.Git(seed, "-c", "core.longpaths=true", "add", ".");
        await GitFixture.Git(seed, "-c", "core.longpaths=true", "commit", "--quiet", "-m", "long path");
        await GitFixture.Git(seed, "push", "--quiet", "origin", "main");
        var head = (await GitFixture.Git(seed, "rev-parse", "HEAD")).Trim();

        // Confirm default Git (core.longpaths=false) fails at worker workspace depth.
        var defaultTarget = Path.Combine(Directory.CreateTempSubdirectory("tutti-long-def-").FullName, Guid.NewGuid().ToString("N"));
        var defaultResult = await GitFixture.Runner.RunAsync(
            new ProcessSpec("git", ["-c", "core.longpaths=false", "clone", "--depth", "1", "--branch", "main", "--", bare, defaultTarget],
                null, TimeSpan.FromSeconds(60)),
            _ => ValueTask.CompletedTask,
            CancellationToken.None);
        Assert.NotEqual(0, defaultResult.ExitCode);

        var workspaces = Workspaces();
        var branch = await workspaces.PrepareAsync(Job(bare, "main"), CancellationToken.None);
        var commit = await workspaces.PrepareAsync(Job(bare, head), CancellationToken.None);
        Assert.True(branch.Succeeded, branch.Error);
        Assert.True(commit.Succeeded, commit.Error);
        Assert.NotEqual(branch.Path, commit.Path);
        Assert.Equal(head, (await GitFixture.Git(branch.Path, "rev-parse", "HEAD")).Trim());
        Assert.Equal(head, (await GitFixture.Git(commit.Path, "rev-parse", "HEAD")).Trim());
        Assert.Equal("long-path-content", File.ReadAllText(@"\\?\" + Path.Combine(branch.Path!, deepRelative)));
        Assert.Equal("long-path-content", File.ReadAllText(@"\\?\" + Path.Combine(commit.Path!, deepRelative)));
        foreach (var workspace in new[] { branch.Path!, commit.Path! })
        {
            Assert.Equal("true", (await GitFixture.Git(workspace, "config", "--local", "--get", "core.longpaths")).Trim());
            File.AppendAllText(Path.Combine(workspace, deepRelative), "changed");
            await GitFixture.Git(workspace, "add", "-A");
            Assert.Contains(Path.GetFileName(deepRelative), await GitFixture.Git(workspace, "diff", "--cached", "--name-only"));
        }
        Assert.Equal(before, await ReadGlobalLongPathsAsync());
    }

    private static async Task<string?> ReadGlobalLongPathsAsync()
    {
        var lines = new List<string>();
        var result = await GitFixture.Runner.RunAsync(
            new ProcessSpec("git", ["config", "--global", "--get", "core.longpaths"], null, TimeSpan.FromSeconds(15)),
            line => { lines.Add(line); return ValueTask.CompletedTask; },
            CancellationToken.None);
        return result.ExitCode == 0 ? lines.LastOrDefault()?.Trim() : null;
    }
}

public class PushBranchIntegrationTests
{
    // L2-030 AC5 with real git: a new commit is pushed to tutti/<jobId> on a local bare remote.
    [IntegrationFact]
    public async Task Pushes_new_commits_to_the_job_branch()
    {
        var repo = await GitFixture.CreateAsync();
        var workspaces = new JobWorkspaces(new WorkspaceProvider(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-data-").FullName)), GitFixture.Runner);
        var job = new JobState { JobId = Guid.NewGuid(), Draft = new JobDraft { Title = "t", Prompt = "p", Repository = new JobRepository(repo.Bare, "main") } };
        var prepared = await workspaces.PrepareAsync(job, CancellationToken.None);
        File.WriteAllText(Path.Combine(prepared.Path!, "CHANGE.md"), "agent work");
        await GitFixture.Git(prepared.Path, "add", ".");
        await GitFixture.Git(prepared.Path, "-c", "user.name=Agent", "-c", "user.email=agent@example.invalid", "commit", "--quiet", "-m", "agent");

        var push = await workspaces.PushBranchAsync(job.JobId, prepared.Path!, prepared.BaseCommit!, CancellationToken.None);

        Assert.Null(push.Error);
        Assert.Equal($"tutti/{job.JobId}", push.Branch);
        Assert.Equal(40, push.HeadCommit!.Length);
        Assert.Equal(push.HeadCommit, (await GitFixture.Git(repo.Bare, "rev-parse", $"refs/heads/tutti/{job.JobId}")).Trim());
    }
}
