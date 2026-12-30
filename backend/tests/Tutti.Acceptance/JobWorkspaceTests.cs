// Traces to: L2-029
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Node.Workspaces;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class JobWorkspaceTests
{
    private static JobState Job(JobRepository? repository = null) => new()
    {
        JobId = Guid.NewGuid(),
        Status = JobStatus.Running,
        Draft = new JobDraft { Title = "t", Prompt = "p", Repository = repository },
    };

    // L2-029 AC3: the workspace path always stays under <data>/workspaces.
    [Fact]
    public async Task Workspace_is_a_fresh_folder_under_the_data_folder()
    {
        var data = new AppDataPaths(TestNode.NewDataDirectory());
        var provider = new WorkspaceProvider(data);
        var id = Guid.NewGuid();

        var path = await provider.CreateAsync(id, CancellationToken.None);
        File.WriteAllText(Path.Combine(path, "left-over.txt"), "x");
        var again = await provider.CreateAsync(id, CancellationToken.None);

        var root = Path.Combine(data.DataDirectory, "workspaces") + Path.DirectorySeparatorChar;
        Assert.StartsWith(root, again);
        Assert.Equal(path, again);
        Assert.Empty(Directory.EnumerateFileSystemEntries(again));
        Assert.Contains(id, await provider.ListAsync(CancellationToken.None));

        await provider.DeleteAsync(id, CancellationToken.None);
        Assert.False(Directory.Exists(path));
    }

    // L2-029 AC6: interrupted attempts remain locally recoverable, isolated and subject to cleanup.
    [Fact]
    public async Task Repeated_attempts_retain_each_checkout_until_cleanup()
    {
        var provider = new WorkspaceProvider(new AppDataPaths(TestNode.NewDataDirectory()));
        var id = Guid.NewGuid();
        var other = await provider.CreateAsync(Guid.NewGuid(), default);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var path = await provider.CreateAsync(id, default);
            Directory.CreateDirectory(Path.Combine(path, ".git"));
            File.WriteAllText(Path.Combine(path, ".git", "HEAD"), $"commit-{attempt}");
            File.WriteAllText(Path.Combine(path, "edit"), $"edit-{attempt}");
        }
        var fresh = await provider.CreateAsync(id, default);
        Assert.Empty(Directory.EnumerateFileSystemEntries(fresh));
        var saved = Directory.GetDirectories(provider.Root, $"{id:N}.attempt-*");
        Assert.Equal(2, saved.Length);
        Assert.Equal(["commit-1", "commit-2"], saved.Select(x => File.ReadAllText(Path.Combine(x, ".git", "HEAD"))).Order());
        Assert.Equal(["edit-1", "edit-2"], saved.Select(x => File.ReadAllText(Path.Combine(x, "edit"))).Order());
        Directory.Delete(fresh);
        Assert.Single(await provider.ListAsync(default), x => x == id);
        await provider.DeleteAsync(id, default);
        Assert.Equal([other], Directory.GetDirectories(provider.Root));
    }

    // L2-029 AC1: a job with a repository runs in a fresh clone at the requested ref, through the user's git, without prompts.
    [Fact]
    public async Task Repository_is_cloned_at_the_ref()
    {
        await using var node = new TestNode();
        var runner = node.Services.GetRequiredService<FakeProcessRunner>();
        runner.Script = (spec, _) =>
        {
            if (spec.Arguments.Contains("clone")) File.WriteAllText(Path.Combine(spec.Arguments[^1], "README.md"), "cloned");
            return Task.FromResult(FakeProcessRunner.Exit(0));
        };
        var job = Job(new JobRepository("https://github.com/example/app.git", "release/1.2"));

        var prepared = await node.Services.GetRequiredService<JobWorkspaces>().PrepareAsync(job, CancellationToken.None);

        Assert.True(prepared.Succeeded);
        Assert.True(File.Exists(Path.Combine(prepared.Path!, "README.md")));
        var clone = runner.Runs.First();
        Assert.Equal("git", clone.FileName);
        string[] expectedArgs = OperatingSystem.IsWindows()
            ? ["-c", "core.longpaths=true", "clone", "--depth", "1", "--no-tags", "--branch", "release/1.2", "--", "https://github.com/example/app.git", prepared.Path!]
            : ["clone", "--depth", "1", "--no-tags", "--branch", "release/1.2", "--", "https://github.com/example/app.git", prepared.Path!];
        Assert.Equal(expectedArgs, clone.Arguments);
        Assert.Equal("0", clone.Environment!["GIT_TERMINAL_PROMPT"]);
    }

    [Fact]
    public async Task Commit_ref_is_fetched_and_checked_out()
    {
        await using var node = new TestNode();
        var runner = node.Services.GetRequiredService<FakeProcessRunner>();
        var sha = new string('a', 40);

        var prepared = await node.Services.GetRequiredService<JobWorkspaces>()
            .PrepareAsync(Job(new JobRepository("git@github.com:example/app.git", sha)), CancellationToken.None);

        Assert.True(prepared.Succeeded);
        var expectedCheckout = OperatingSystem.IsWindows()
            ? "-c core.longpaths=true checkout --quiet --detach FETCH_HEAD"
            : "checkout --quiet --detach FETCH_HEAD";
        Assert.Equal(
            ["init --quiet", "remote add origin git@github.com:example/app.git", $"fetch --depth 1 origin {sha}", expectedCheckout],
            runner.Runs.Select(r => string.Join(' ', r.Arguments)).Take(4));
    }

    // L2-029 AC2: a failed clone gives a "Repository checkout failed:" summary.
    [Fact]
    public async Task Failed_clone_is_reported()
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (_, _) =>
            Task.FromResult(FakeProcessRunner.Exit(128, "Cloning into '/w'...", "fatal: Remote branch nope not found in upstream origin"));

        var prepared = await node.Services.GetRequiredService<JobWorkspaces>()
            .PrepareAsync(Job(new JobRepository("https://github.com/example/app.git", "nope")), CancellationToken.None);

        Assert.False(prepared.Succeeded);
        Assert.Equal("Repository checkout failed: git clone failed (exit 128): fatal: Remote branch nope not found in upstream origin", prepared.Error);
    }

    [Fact]
    public async Task Missing_git_is_reported()
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (_, _) => Task.FromResult(FakeProcessRunner.NotStarted("No such file"));

        var prepared = await node.Services.GetRequiredService<JobWorkspaces>()
            .PrepareAsync(Job(new JobRepository("https://github.com/example/app.git", null)), CancellationToken.None);

        Assert.StartsWith("Repository checkout failed: git could not be started", prepared.Error);
    }

    // L2-029: workspaces are deleted 24 h after the job ends, or at once when disk space is low.
    [Fact]
    public async Task Janitor_deletes_old_and_low_disk_workspaces()
    {
        await using var node = new TestNode();
        var services = node.Services;
        var time = services.GetRequiredService<FakeTimeProvider>();
        var store = services.GetRequiredService<LedgerStore>();
        var provider = services.GetRequiredService<IWorkspaceProvider>();
        var disk = services.GetRequiredService<FakeDiskSpace>();
        var janitor = services.GetRequiredService<WorkspaceJanitor>();
        var origin = Guid.NewGuid();
        long seq = 0;
        var t = HybridTimestamp.Pack(time.GetUtcNow().ToUnixTimeMilliseconds(), 0);

        Guid Make(bool finished)
        {
            var id = Guid.NewGuid();
            store.Append(new JobCreated { JobId = id, Origin = origin, Sequence = ++seq, Timestamp = ++t, Draft = new JobDraft { Title = "t", Prompt = $"p{id}" } });
            if (finished) store.Append(new JobCancelled { JobId = id, Origin = origin, Sequence = ++seq, Timestamp = ++t });
            provider.CreateAsync(id, CancellationToken.None).Wait();
            return id;
        }

        var finished = Make(finished: true);
        var active = Make(finished: false);

        time.Advance(TimeSpan.FromHours(23));
        await janitor.SweepAsync(CancellationToken.None);
        Assert.Equal(2, (await provider.ListAsync(CancellationToken.None)).Count);

        time.Advance(TimeSpan.FromHours(2));
        await janitor.SweepAsync(CancellationToken.None);
        Assert.Equal([active], await provider.ListAsync(CancellationToken.None));

        var recent = Make(finished: true);
        disk.FreeBytes = 512L * 1024 * 1024;
        await janitor.SweepAsync(CancellationToken.None);
        Assert.Equal([active], await provider.ListAsync(CancellationToken.None));
        Assert.DoesNotContain(recent, await provider.ListAsync(CancellationToken.None));
        _ = finished;
    }
}
