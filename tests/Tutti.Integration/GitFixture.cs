using Microsoft.Extensions.Logging.Abstractions;
using Tutti.Node.Adapters;
using Tutti.Node.Seams;

namespace Tutti.Integration;

/// <summary>A local bare repository with commits on <c>main</c> and a <c>feature</c> branch, built with the real git.</summary>
public sealed class GitFixture
{
    public static readonly ProcessRunner Runner = new(TimeProvider.System, NullLogger<ProcessRunner>.Instance);

    public string Bare { get; } = Directory.CreateTempSubdirectory("tutti-bare-").FullName;
    public string FeatureCommit { get; private set; } = "";

    public static async Task<string> Git(string? cwd, params string[] args)
    {
        var lines = new List<string>();
        var env = new Dictionary<string, string?>
        {
            ["GIT_AUTHOR_NAME"] = "Tutti", ["GIT_AUTHOR_EMAIL"] = "tutti@example.invalid",
            ["GIT_COMMITTER_NAME"] = "Tutti", ["GIT_COMMITTER_EMAIL"] = "tutti@example.invalid",
        };
        var r = await Runner.RunAsync(new ProcessSpec("git", args, cwd, TimeSpan.FromSeconds(60), env), l => { lines.Add(l); return ValueTask.CompletedTask; }, CancellationToken.None);
        if (r.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {string.Join('\n', lines)}");
        return string.Join('\n', lines);
    }

    public static async Task<GitFixture> CreateAsync()
    {
        var f = new GitFixture();
        await Git(f.Bare, "init", "--bare", "--quiet", "--initial-branch=main");
        var work = Directory.CreateTempSubdirectory("tutti-seed-").FullName;
        await Git(work, "clone", "--quiet", f.Bare, ".");
        await Git(work, "checkout", "--quiet", "-b", "main");
        File.WriteAllText(Path.Combine(work, "README.md"), "main");
        await Git(work, "add", ".");
        await Git(work, "commit", "--quiet", "-m", "main");
        await Git(work, "push", "--quiet", "origin", "main");
        await Git(work, "checkout", "--quiet", "-b", "feature");
        File.WriteAllText(Path.Combine(work, "README.md"), "feature");
        await Git(work, "commit", "--quiet", "-am", "feature");
        await Git(work, "push", "--quiet", "origin", "feature");
        f.FeatureCommit = (await Git(work, "rev-parse", "HEAD")).Trim();
        return f;
    }
}
