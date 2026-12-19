using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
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

    // L2-029 AC2 with real git: a missing ref is a checkout failure.
    [IntegrationFact]
    public async Task Missing_ref_fails_the_checkout()
    {
        var repo = await GitFixture.CreateAsync();
        var prepared = await Workspaces().PrepareAsync(Job(repo.Bare, "no-such-branch"), CancellationToken.None);

        Assert.StartsWith("Repository checkout failed: ", prepared.Error);
    }
}
