using System.Text.Json;
using Tutti.Node.Jobs;

namespace Tutti.Node.Workspaces;

public sealed partial class JobWorkspaces
{
    internal async Task<string?> CurrentBranchAsync(string path, CancellationToken ct)
    {
        var (error, lines) = await GitWithOutputAsync(["symbolic-ref", "--quiet", "--short", "HEAD"], path, ct);
        return error is null ? lines.LastOrDefault() : null;
    }

    /// <summary>The checkout's HEAD when it is new since <paramref name="start"/> and on the remote branch (L2-270 AC5).</summary>
    public async Task<string?> PublishedHeadAsync(string path, string url, string start, CancellationToken ct) =>
        await HeadAsync(path, ct) is { } head && head != start && await CurrentBranchAsync(path, ct) is { } branch &&
        await PublishedAsync(path, url, branch, head, ct) ? head : null;

    /// <summary>
    /// Counts the work from where the first attempt started, when the fresh checkout includes what an earlier attempt
    /// published. The commit it already made then satisfies the check for a new one, and isn't made twice (L2-270 AC5).
    /// </summary>
    public async Task<PreparedWorkspace> ContinueFromAsync(PreparedWorkspace workspace, string firstBase, string published, CancellationToken ct)
    {
        var path = workspace.Path!;
        // The checkout has one commit; its history shows whether that one follows from the earlier attempt's.
        await GitAsync(["fetch", "--quiet", "--no-tags", "--unshallow", "origin"], path, ct);
        return await GitAsync(["merge-base", "--is-ancestor", published, "HEAD"], path, ct) is null &&
            await GitAsync(["merge-base", "--is-ancestor", firstBase, published], path, ct) is null
            ? workspace with { BaseCommit = firstBase } : workspace;
    }

    // L2-030 AC9 and L2-113 AC7. A dry run or an agent's assertion is not remote evidence.
    public async Task<BranchPush> VerifyImplementationAsync(PreparedWorkspace workspace, JobRepository? repo,
        string? branch, JsonElement? evidence, CancellationToken ct, string? mark = null)
    {
        var path = workspace.Path!;
        var failure = new BranchPush(null, null, "Git publication failed: could not verify the implementation on the remote branch.");
        string? head = null;
        if (repo is not null)
        {
            head = await HeadAsync(path, ct);
            // An earlier attempt pushed, and nobody heard of it: the branch itself says so.
            var unchanged = head == workspace.BaseCommit || evidence is { ValueKind: JsonValueKind.Object } said &&
                said.TryGetProperty("checkpoints", out var claims) && claims.ValueKind == JsonValueKind.Array &&
                claims.EnumerateArray().Any(c => c.GetProperty("action").GetString() == "unchanged");
            if (mark is not null && unchanged && branch is not null && await MarkedAsync(path, repo.Url, branch, mark, ct) is { } earlier)
                return new(branch, earlier, null);
            if (head is null || workspace.BaseCommit is not { } start || head == start)
                return failure with { Error = "Git publication failed: implementation requires a new commit." };
            if (branch is null || await GitAsync(["merge-base", "--is-ancestor", start, head], path, ct) != null ||
                !await PublishedAsync(path, repo.Url, branch, head, ct)) return failure;
            if (evidence is null) return new(branch, head, null);
        }

        // Workflow schemas validate the HTTPS GitHub URLs and full SHAs before we reach here.
        if (evidence is not { ValueKind: JsonValueKind.Object } output ||
            !output.TryGetProperty("checkpoints", out var receipts) || receipts.ValueKind != JsonValueKind.Array)
            return failure;

        DirectoryInfo? scratch = null;
        try
        {
            if (repo is null)
            {
                scratch = Directory.CreateTempSubdirectory("tutti-checkpoints-");
                path = scratch.FullName;
                if (await GitAsync(["init", "--bare", "--quiet"], path, ct) != null) return failure;
            }

            BranchPush? proof = null;
            foreach (var receipt in receipts.EnumerateArray())
            {
                var url = receipt.GetProperty("repository").GetString()!;
                var target = receipt.GetProperty("branch").GetString()!;
                var sha = receipt.GetProperty("commit").GetString()!;
                if (!Uri.TryCreate(url, UriKind.Absolute, out var remote) || remote.Scheme != "https" ||
                    remote.Authority != "github.com" || remote.UserInfo.Length != 0 || !CommitSha().IsMatch(sha)) return failure;
                if (receipt.GetProperty("action").GetString() != "pushed") return failure;
                if (repo is not null)
                {
                    if (target != branch || !SameRepository(repo.Url, url)) return failure;
                    if (sha == head)
                    {
                        proof = new(branch, head, null);
                        continue;
                    }
                }
                if (!await PublishedAsync(path, repo?.Url ?? url, target, sha, ct)) return failure;
                if (repo is null) proof = new(target, sha, null);
            }
            return proof ?? failure;
        }
        finally { if (scratch is not null) WorkspaceProvider.ForceDelete(scratch.FullName); }
    }

    private async Task<string?> MarkedAsync(string path, string url, string branch, string mark, CancellationToken ct)
    {
        // The checkout may have only its first commit, and the branch may have moved since the push.
        await GitAsync(["fetch", "--quiet", "--no-tags", "--unshallow", "origin"], path, ct);
        if (await GitAsync(["fetch", "--no-tags", "--", url, $"refs/heads/{branch}"], path, ct) is not null) return null;
        var (error, lines) = await GitWithOutputAsync(["log", "--format=%H", "--fixed-strings", $"--grep={mark}", "-n", "1", "FETCH_HEAD"], path, ct);
        return error is null && lines.LastOrDefault()?.Trim() is { } sha && CommitSha().IsMatch(sha) ? sha : null;
    }

    private static string Normalize(string url)
    {
        var value = url.TrimEnd('/').Replace("git@github.com:", "https://github.com/")
            .Replace("ssh://git@github.com/", "https://github.com/");
        return value.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;
    }

    internal static bool IsGitHub(string url) => Normalize(url).StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase);

    internal static bool SameRepository(string configured, string reported)
    {
        return Normalize(configured).Equals(Normalize(reported), StringComparison.OrdinalIgnoreCase);
    }

    private async Task<bool> PublishedAsync(string path, string url, string branch, string sha, CancellationToken ct)
    {
        var reference = $"refs/heads/{branch}";
        return await GitAsync(["check-ref-format", reference], path, ct) is null &&
            await GitAsync(["fetch", "--no-tags", "--filter=tree:0", "--", url, reference], path, ct) is null &&
            await GitAsync(["merge-base", "--is-ancestor", sha, "FETCH_HEAD"], path, ct) is null;
    }
}
