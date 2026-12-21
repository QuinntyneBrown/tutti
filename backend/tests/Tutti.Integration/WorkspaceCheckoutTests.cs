using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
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
