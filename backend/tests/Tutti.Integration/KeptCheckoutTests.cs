// Traces to: L2-274
using System.Diagnostics;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Node.Workspaces;

namespace Tutti.Integration;

/// <summary>Going on in a job's checkout with the real git (L2-274).</summary>
public class KeptCheckoutTests
{
    private static readonly Guid Self = Guid.NewGuid();
    private readonly WorkspaceProvider _provider = new(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-data-").FullName));
    private JobWorkspaces Workspaces => new(_provider, GitFixture.Runner);

    private static JobState Job(string url) => new()
    {
        JobId = Guid.NewGuid(),
        Draft = new JobDraft { Title = "t", Prompt = "p", Repository = new JobRepository(url, "main") },
    };

    private static JobState Again(JobState job, Guid? node = null) => job with { AttemptCount = job.AttemptCount + 1, PreviousRun = new(node ?? Self, "interrupted") };

    /// <summary>A checkout with one commit, one changed and one new file, as an interrupted agent leaves it.</summary>
    private async Task<(JobState Job, PreparedWorkspace First)> WorkedAsync()
    {
        var job = Job(new Uri((await GitFixture.CreateAsync()).Bare).AbsoluteUri);
        var first = await Workspaces.PrepareAsync(job, default, Self);
        Assert.Null(first.Kept);
        File.WriteAllText(Path.Combine(first.Path!, "README.md"), "committed");
        await GitFixture.Git(first.Path, "commit", "-am", "Add the export");
        File.WriteAllText(Path.Combine(first.Path!, "README.md"), "changed");
        File.WriteAllText(Path.Combine(first.Path!, "new.txt"), "new");
        return (job, first);
    }

    // AC1, AC2
    [IntegrationFact]
    public async Task Keeps_commits_and_uncommitted_files_and_lists_them()
    {
        var (job, first) = await WorkedAsync();
        // What Tutti itself fetches to verify a publication must not make the checkout look damaged.
        await Workspaces.PublishedHeadAsync(first.Path!, job.Draft.Repository!.Url, first.BaseCommit!, default);
        File.WriteAllText(Path.Combine(first.Path!, ".git", "index.lock"), ""); // git was killed too

        var next = await Workspaces.PrepareAsync(Again(job), default, Self);

        Assert.Equal((first.Path, first.BaseCommit), (next.Path, next.BaseCommit));
        Assert.Equal("changed", File.ReadAllText(Path.Combine(next.Path!, "README.md")));
        Assert.Matches("^Commits since the start:\n- [0-9a-f]+ Add the export\nUncommitted files:\n- M README.md\n- \\?\\? new.txt\n$", next.Kept);
        await GitFixture.Git(next.Path, "commit", "-am", "more"); // the stale lock is gone
    }

    // AC3, AC4
    [IntegrationTheory]
    [InlineData("other-computer")]
    [InlineData("other-revision")]
    [InlineData("lost-object")]
    [InlineData("no-git-folder")]
    [InlineData("other-remote")]
    [InlineData("no-record")]
    [InlineData("other-ref")]
    public async Task Anything_else_starts_clean_and_keeps_the_old_checkout(string problem)
    {
        var (job, first) = await WorkedAsync();
        var path = first.Path!;
        var again = Again(job, problem == "other-computer" ? Guid.NewGuid() : null);
        switch (problem)
        {
            case "other-revision":
                await GitFixture.Git(path, "checkout", "--quiet", "--orphan", "elsewhere");
                await GitFixture.Git(path, "commit", "-am", "unrelated");
                break;
            case "lost-object":
                var tree = (await GitFixture.Git(path, "rev-parse", "HEAD:README.md")).Trim();
                var file = Path.Combine(path, ".git", "objects", tree[..2], tree[2..]);
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
                break;
            case "no-git-folder": Directory.Move(Path.Combine(path, ".git"), Path.Combine(path, "git")); break;
            case "other-remote": await GitFixture.Git(path, "remote", "set-url", "origin", "https://example.invalid/x.git"); break;
            case "no-record": File.WriteAllText(path + ".json", "{"); break;
            case "other-ref": again = again with { Draft = again.Draft with { Repository = again.Draft.Repository! with { Ref = "feature" } } }; break;
        }

        var next = await Workspaces.PrepareAsync(again, default, Self);

        Assert.True(next.Succeeded, next.Error);
        Assert.Null(next.Kept);
        Assert.Equal(problem == "other-ref" ? "feature" : "main", File.ReadAllText(Path.Combine(path, "README.md")));
        var aside = Assert.Single(Directory.GetDirectories(_provider.Root, "*.attempt-*"));
        Assert.Equal("changed", File.ReadAllText(Path.Combine(aside, "README.md")));
    }

    [IntegrationFact]
    public async Task A_publication_goes_on_only_on_its_own_branch()
    {
        var (job, first) = await WorkedAsync();
        await GitFixture.Git(first.Path, "checkout", "--quiet", "-b", "side");
        Assert.NotNull((await Workspaces.PrepareAsync(Again(job), default, Self)).Kept);
        Assert.Null((await Workspaces.ForPublication(windows: false).PrepareAsync(Again(job), default, Self)).Kept);
    }

    // An agent that outlived a crashed node must not work beside the next one.
    [IntegrationFact]
    public async Task Stops_the_agent_that_a_crashed_node_left_behind()
    {
        if (OperatingSystem.IsWindows()) return; // uses sleep
        var (job, first) = await WorkedAsync();
        using var left = Process.Start("sleep", "600");
        using var other = Process.Start("sleep", "600");
        try
        {
            JobWorkspaces.WriteRecord(first.Path!, first.Record! with { ProcessId = left.Id, ProcessStartedAt = left.StartTime });
            Assert.NotNull((await Workspaces.PrepareAsync(Again(job), default, Self)).Kept);
            Assert.True(left.WaitForExit(5000));

            // The same ID with another start time is somebody else's process.
            JobWorkspaces.WriteRecord(first.Path!, first.Record! with { ProcessId = other.Id, ProcessStartedAt = other.StartTime.AddHours(-1) });
            Assert.NotNull((await Workspaces.PrepareAsync(Again(job), default, Self)).Kept);
            Assert.False(other.HasExited);
        }
        finally { other.Kill(); }
    }

    [IntegrationFact]
    public async Task Tells_the_process_that_was_started()
    {
        if (OperatingSystem.IsWindows()) return;
        (int Id, DateTimeOffset At)? started = null;
        await GitFixture.Runner.RunAsync(new ProcessSpec("sleep", ["0.2"], null, null) { OnStarted = (id, at) => started = (id, at) }, null, default);
        Assert.NotNull(started);
        Assert.True(DateTimeOffset.Now - started.Value.At < TimeSpan.FromMinutes(1));
    }
}
