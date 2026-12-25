using System.Text;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Workspaces;

namespace Tutti.Node.Worker;

/// <summary>The input folder of a job, what to tell its agent about it, or why it could not be filled.</summary>
public sealed record PreparedInputs(string? Folder = null, string Text = "", string? Error = null);

public interface IJobInputs
{
    /// <param name="doing">Told what is being fetched, for the job's page.</param>
    Task<PreparedInputs> PrepareAsync(JobState job, string workspace, Action<string> doing, CancellationToken ct);
}

/// <summary>
/// Puts the files that earlier steps published in a read-only folder beside the job's checkout (L2-287). Every attempt
/// gets a fresh copy, so an earlier attempt cannot have changed it.
/// </summary>
internal sealed class JobInputs(LedgerStore ledger, ArtifactTransfers transfers, PeerTable peers, TimeProvider time, ILogger<JobInputs> logger) : IJobInputs
{
    public const string EnvironmentVariable = "TUTTI_INPUT_DIR";

    /// <summary>What a computer needs to take a job with input files: an older Tutti would start it without them.</summary>
    public const string Capability = "input:files";

    /// <summary>The waits between tries for a file whose computer cannot be reached.</summary>
    public static readonly IReadOnlyList<TimeSpan> Waits = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)];

    public static string PathFor(string workspace) => workspace + ".inputs";

    public async Task<PreparedInputs> PrepareAsync(JobState job, string workspace, Action<string> doing, CancellationToken ct)
    {
        var root = PathFor(workspace);
        if (Directory.Exists(root)) WorkspaceProvider.ForceDelete(root);
        if (job.Draft.InputsFrom is not { Count: > 0 } sources) return new();
        Directory.CreateDirectory(root);
        var text = new StringBuilder($"Files from earlier steps are in {root}, which is also in {EnvironmentVariable}. You may read them there. Do not change them; copy what you want to edit. One folder per step:\n");
        var number = 0;
        foreach (var id in sources)
        {
            number++;
            var source = ledger.GetJob(id);
            var title = source?.Draft.Title ?? id.ToString();
            var name = $"{number}-{Slug(title)}";
            var folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
            var files = source is null ? [] : ArtifactStore.List(source);
            foreach (var file in files)
            {
                var (bytes, reason) = await FetchAsync(source!, file, title, doing, ct);
                if (bytes is null || !ArtifactInfo.IsSafeName(file.Name))
                {
                    WorkspaceProvider.ForceDelete(root);
                    return new(Error: $"Couldn't get the file {file.Name} that step \"{title}\" published. {reason ?? "Its name is not safe."}");
                }
                var path = Path.Combine(folder, file.Name);
                await File.WriteAllBytesAsync(path, bytes, ct);
                if (OperatingSystem.IsWindows()) File.SetAttributes(path, FileAttributes.ReadOnly);
                else File.SetUnixFileMode(path, UnixFileMode.UserRead);
            }
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            text.Append($"- {name}: \"{title.ReplaceLineEndings(" ")}\"{(files.Count == 0 ? ", which published no files" : "")}\n");
        }
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return new(root, text.Append('\n').ToString());
    }

    private async Task<(byte[]? Bytes, string? Reason)> FetchAsync(JobState source, ArtifactInfo file, string title, Action<string> doing, CancellationToken ct)
    {
        if (ArtifactStore.SavedJson(source) is { } saved && saved.Info.Id == file.Id) return (saved.Content, null);
        var computer = peers.Snapshot().FirstOrDefault(p => p.NodeId == source.Node)?.Name ?? "The computer that made it";
        for (var attempt = 0; ; attempt++)
        {
            doing($"Fetching {file.Name} from \"{title}\"" + (attempt == 0 ? "" : $", try {attempt + 1} of {Waits.Count + 1}"));
            var (bytes, unavailable) = await transfers.FetchAsync(source, file, ct);
            if (bytes is not null && file.Matches(bytes)) return (bytes, null);
            if (bytes is null && !unavailable) return (null, $"{computer} no longer has it.");
            var reason = bytes is null ? $"{computer} can't be reached." : "What arrived is not what was published.";
            logger.LogWarning("Could not get artifact {File} of job {JobId}: {Reason}", file.Id, source.JobId, reason);
            if (attempt == Waits.Count) return (null, reason);
            await Task.Delay(Waits[attempt], time, ct);
        }
    }

    /// <summary>A folder name that is safe everywhere. The number before it keeps two steps apart.</summary>
    private static string Slug(string title)
    {
        var slug = new StringBuilder();
        foreach (var c in title.ToLowerInvariant())
        {
            if (slug.Length == 40) break;
            if (char.IsAsciiLetterOrDigit(c)) slug.Append(c);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }
        return slug.ToString().Trim('-') is { Length: > 0 } name ? name : "step";
    }
}
