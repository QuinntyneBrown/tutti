using System.Text;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Workspaces;

namespace Tutti.Node.Worker;

/// <summary>The variables that a job gets, what to tell its agent about them, or why something was missing.</summary>
public sealed record PreparedInputs(IReadOnlyDictionary<string, string?> Environment, string Text = "", string? Error = null, Tools.ToolSession? Tools = null)
{
    public PreparedInputs(string error) : this(new Dictionary<string, string?>(), Error: error) { }
}

public interface IJobInputs
{
    /// <param name="doing">Told what is being fetched, for the job's page.</param>
    Task<PreparedInputs> PrepareAsync(JobState job, string workspace, Action<string> doing, CancellationToken ct);

    /// <summary>Deletes what only this attempt needed.</summary>
    void Release(string workspace);
}

/// <summary>
/// Puts the files that earlier steps published in a read-only folder beside the job's checkout (L2-287). Every attempt
/// gets a fresh copy, so an earlier attempt cannot have changed it.
/// </summary>
internal sealed class JobInputs(LedgerStore ledger, ArtifactTransfers transfers, PeerTable peers, Settings.JobFolders folders, Settings.SignIns signIns, Settings.ToolServers toolServers, Tools.ToolSessions sessions, TimeProvider time, ILogger<JobInputs> logger) : IJobInputs
{
    public const string EnvironmentVariable = "TUTTI_INPUT_DIR";

    /// <summary>What a computer needs to take a job with input files: an older Tutti would start it without them.</summary>
    public const string Capability = "input:files";

    /// <summary>The waits between tries for a file whose computer cannot be reached.</summary>
    public static readonly IReadOnlyList<TimeSpan> Waits = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)];

    public static string PathFor(string workspace) => workspace + ".inputs";

    private static string CopiesFor(string workspace) => workspace + ".folders";

    /// <summary>The folders beside a checkout that belong to its job.</summary>
    public static IEnumerable<string> Beside(string workspace) => new[] { PathFor(workspace), CopiesFor(workspace), Tools.AgentTools.FolderFor(workspace) }.Where(Directory.Exists);

    public void Release(string workspace)
    {
        try
        {
            foreach (var folder in new[] { CopiesFor(workspace), Tools.AgentTools.FolderFor(workspace) })
                if (Directory.Exists(folder)) WorkspaceProvider.ForceDelete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.LogWarning(ex, "Could not delete what only the attempt needed"); }
    }

    public async Task<PreparedInputs> PrepareAsync(JobState job, string workspace, Action<string> doing, CancellationToken ct)
    {
        var environment = new Dictionary<string, string?>();
        var text = new StringBuilder();
        if (await FoldersAsync(job, workspace, environment, text, doing, ct) is { } missing) return new(missing);
        if (await FilesAsync(job, workspace, environment, text, doing, ct) is { } failed) return new(failed);
        if (await SignInsAsync(job, environment, text, ct) is { } refused) return new(refused);
        // Last, so nothing can fail after the servers have started.
        try { return new(environment, Tools: await ToolsAsync(job, text, doing, ct), Text: text.ToString()); }
        catch (Tools.ToolServerException ex) { return new(ex.Message); }
    }

    /// <summary>L2-290: connects to the tool servers that the job asked for. The caller ends the session.</summary>
    private async Task<Tools.ToolSession?> ToolsAsync(JobState job, StringBuilder text, Action<string> doing, CancellationToken ct)
    {
        var asked = Settings.JobAccess.Asked(job.Draft, Settings.JobAccess.ToolServer).ToArray();
        if (asked.Length == 0) return null;
        var targets = new List<(string, Tools.ToolTarget)>();
        text.Append("You have the tools of these servers, over MCP. Prefer them to other ways of using the same app:\n");
        foreach (var key in asked)
        {
            if (toolServers.All.FirstOrDefault(s => s.Key == key) is not { } server) throw new Tools.ToolServerException($"This computer no longer offers the tool server {key}.");
            try { targets.Add((key, await toolServers.TargetAsync(server, job, ct))); }
            catch (Tools.ToolServerException ex) { throw new Tools.ToolServerException($"The tool server {server.Name} can't be used. {ex.Message}"); }
            text.Append($"- \"{server.Name}\": the MCP server {Tools.AgentTools.NameOf(key)}\n");
        }
        text.Append('\n');
        doing(targets.Count == 1 ? $"Connecting to the tool server {targets[0].Item2.Name}" : "Connecting to tool servers");
        return await sessions.OpenAsync(targets, ct);
    }

    /// <summary>L2-288: the folders that the job asked for. The agent gets the path of one it may change, and a copy of any other.</summary>
    private async Task<string?> FoldersAsync(JobState job, string workspace, Dictionary<string, string?> environment, StringBuilder text,
        Action<string> doing, CancellationToken ct)
    {
        Release(workspace);
        var asked = Settings.JobAccess.Asked(job.Draft, Settings.JobAccess.Folder).ToArray();
        if (asked.Length == 0) return null;
        text.Append("Besides your working directory, you may use these folders on this computer. Never write where they are in your answer, in published files or in commits: use the folder's name and the paths inside it.\n");
        foreach (var key in asked)
        {
            if (folders.All.FirstOrDefault(f => f.Key == key) is not { } folder)
            {
                if (job.AttemptCount == 0) return $"This computer no longer offers the folder {key}.";
                text.AppendLine($"- Folder {key} unavailable. Use an authorized alternative or document why the affected scope is impossible.");
                continue;
            }
            try
            {
                var path = await Task.Run(() => folders.Open(folder), ct);
                if (!folder.Write)
                {
                    doing($"Copying the folder {folder.Name}");
                    var copy = Path.Combine(CopiesFor(workspace), key);
                    await Task.Run(() => folders.Copy(path, copy, ct), ct);
                    path = copy;
                }
                var variable = Settings.JobAccess.Variable("TUTTI_FOLDER_", key);
                environment[variable] = path;
                text.Append($"- \"{folder.Name}\": {path}, also in {variable}. ").Append(folder.Write
                    ? "You may read and change it. These are the owner's own files, so delete or replace only what the task asks for.\n"
                    : "This is a copy. Changes to it are lost when you finish.\n");
            }
            catch (Exception ex) when (ex is Settings.JobFolderException or IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Job {JobId}: the folder {Folder} can't be used", job.JobId, folder.Name);
                if (job.AttemptCount > 0)
                {
                    text.AppendLine($"- Folder {folder.Name} unavailable. Repair or descope only the affected work.");
                    continue;
                }
                return $"The folder {folder.Name} can't be used. {(ex is Settings.JobFolderException ? ex.Message : "Its files can't be read or copied.")}";
            }
        }
        text.Append('\n');
        return null;
    }

    /// <summary>L2-289: the values of the sign-ins that the job asked for, as variables of this attempt only.</summary>
    private async Task<string?> SignInsAsync(JobState job, Dictionary<string, string?> environment, StringBuilder text, CancellationToken ct)
    {
        var asked = Settings.JobAccess.Asked(job.Draft, Settings.JobAccess.SignIn).ToArray();
        if (asked.Length == 0) return null;
        text.Append("You may sign in with these accounts. Their values are in environment variables. Use the variables by name. Never print a value or write it to an answer, a file or a commit, and use it only for the app it is for.\n");
        foreach (var name in asked)
        {
            try
            {
                var (signIn, values) = await signIns.OpenAsync(name, job, ct);
                foreach (var (variable, value) in values)
                    if (!environment.TryAdd(variable, value)) return $"Two sign-ins of this job have the variable {variable}. Rename one in Settings.";
                text.Append($"- \"{signIn.Name}\": {string.Join(", ", values.Keys)}\n");
            }
            catch (Settings.SignInException ex) { return ex.Message; }
        }
        text.Append('\n');
        return null;
    }

    private async Task<string?> FilesAsync(JobState job, string workspace, Dictionary<string, string?> environment, StringBuilder text,
        Action<string> doing, CancellationToken ct)
    {
        var root = PathFor(workspace);
        if (Directory.Exists(root)) WorkspaceProvider.ForceDelete(root);
        var hasSources = job.Draft.InputsFrom is { Count: > 0 };
        var prior = PriorCheckpoint(job);
        if (!hasSources && prior is null) return null;
        Directory.CreateDirectory(root);
        environment[EnvironmentVariable] = root;
        if (hasSources)
        {
            text.Append($"Files from earlier steps are in {root}, which is also in {EnvironmentVariable}. You may read them there. Do not change them; copy what you want to edit. One folder per step:\n");
            var number = 0;
            foreach (var id in job.Draft.InputsFrom!)
            {
                number++;
                var source = ledger.GetJob(id);
                var title = source?.Draft.Title ?? id.ToString();
                var name = $"{number}-{Slug(title)}";
                var folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
                var files = source is null ? [] : ArtifactStore.List(source);
                foreach (var file in files)
                {
                    if (!ArtifactInfo.IsSafeName(file.Name)) return $"Unsafe input from {title}.";
                    var path = Path.Combine(folder, file.Name);
                    var reason = await CopyInputAsync(source!, file, title, path, doing, ct);
                    if (reason is not null)
                    {
                        WorkspaceProvider.ForceDelete(root);
                        return $"Couldn't get the file {file.Name} that step \"{title}\" published. {reason}";
                    }
                    if (source!.Result?.Artifacts is { Count: > 0 })
                        text.AppendLine($"  {name}/{file.Name} · original version {file.Id} · https://tutti.local/artifacts/{file.Id}/content?version={file.Id}");
                    if (OperatingSystem.IsWindows()) File.SetAttributes(path, FileAttributes.ReadOnly);
                    else File.SetUnixFileMode(path, UnixFileMode.UserRead);
                }
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                text.Append($"- {name}: \"{title.ReplaceLineEndings(" ")}\"{(files.Count == 0 ? ", which published no files" : "")}\n");
            }
        }
        if (prior is { } checkpoint)
        {
            const string name = "prior-attempt";
            var folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
            var copied = new List<string>();
            foreach (var file in checkpoint.Files)
            {
                if (!ArtifactInfo.IsSafeName(file.Name)) continue;
                var path = Path.Combine(folder, file.Name);
                var reason = await CopyInputAsync(checkpoint.Source, file, "prior attempt", path, doing, ct);
                if (reason is not null)
                {
                    logger.LogWarning("Could not hydrate prior checkpoint file {File} for job {JobId}: {Reason}", file.Name, job.JobId, reason);
                    continue;
                }
                copied.Add(file.Name);
                if (OperatingSystem.IsWindows()) File.SetAttributes(path, FileAttributes.ReadOnly);
                else File.SetUnixFileMode(path, UnixFileMode.UserRead);
            }
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            if (copied.Count > 0)
                text.Append($"Durable checkpoint files from an earlier attempt are in {root}/{name} ({string.Join(", ", copied)}). Reuse valid completed items instead of redoing them.\n");
        }
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        text.Append('\n');
        return null;
    }

    private (JobState Source, IReadOnlyList<ArtifactInfo> Files)? PriorCheckpoint(JobState job)
    {
        if (job.LastAttempt?.Artifacts is { Count: > 0 } selfFiles)
            return (job with { Node = job.LastAttempt.ArtifactNode ?? job.PreviousRun?.Node ?? job.Node }, selfFiles);
        if (job.RetryOf is { } previousId && ledger.GetJob(previousId) is { } previous && previous.Draft.LocalOnly == job.Draft.LocalOnly)
        {
            if (previous.Result?.Artifacts is { Count: > 0 } published) return (previous, published);
            if (previous.LastAttempt?.Artifacts is { Count: > 0 } saved)
                return (previous with { Node = previous.LastAttempt.ArtifactNode ?? previous.PreviousRun?.Node ?? previous.Node }, saved);
        }
        return null;
    }

    private async Task<string?> CopyInputAsync(JobState source, ArtifactInfo file, string title, string path, Action<string> doing, CancellationToken ct)
    {
        if (ArtifactStore.SavedJson(source) is { } saved && saved.Info.Id == file.Id)
        {
            await File.WriteAllBytesAsync(path, saved.Content, ct);
            return null;
        }
        var computer = peers.Snapshot().FirstOrDefault(p => p.NodeId == source.Node)?.Name ?? "The computer that made it";
        for (var attempt = 0; ; attempt++)
        {
            doing($"Fetching {file.Name} from \"{title}\"" + (attempt == 0 ? "" : $", try {attempt + 1} of {Waits.Count + 1}"));
            if (transfers.Deleted(file.Id)) return "The file was deleted.";
            if (file.Size > ArtifactCollector.MaxFile)
            {
                if (await transfers.Original(source, file, ct) is { } original)
                {
                    await using var input = File.OpenRead(original);
                    await using var output = File.Create(path);
                    await input.CopyToAsync(output, ct);
                    return null;
                }
                if (attempt == Waits.Count) return $"{computer} could not supply the verified file.";
                await Task.Delay(Waits[attempt], time, ct);
                continue;
            }
            var (bytes, unavailable) = await transfers.FetchAsync(source, file, ct, preferReplica: true);
            if (bytes is not null && file.Matches(bytes))
            {
                await File.WriteAllBytesAsync(path, bytes, ct);
                return null;
            }
            if (bytes is null && !unavailable) return $"{computer} no longer has it.";
            var reason = bytes is null ? $"{computer} can't be reached." : "What arrived is not what was published.";
            logger.LogWarning("Could not get artifact {File} of job {JobId}: {Reason}", file.Id, source.JobId, reason);
            if (attempt == Waits.Count) return reason;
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
