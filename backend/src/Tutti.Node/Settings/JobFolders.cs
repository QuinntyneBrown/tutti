using System.IO.Enumeration;
using System.Text;
using System.Text.RegularExpressions;
using Tutti.Node.Seams;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Settings;

/// <summary>What a step may ask a computer for by name (L2-288). A name becomes a capability, which is all that peers see.</summary>
public static partial class JobAccess
{
    public const string Folder = "folder:";
    /// <summary>"sign-in:studio" says that a computer has it, "sign-in:studio:1a2b3c4d" that this workflow may use it (L2-289).</summary>
    public const string SignIn = "sign-in:";
    public const string ToolServer = "tools:";
    /// <summary>Stands where the workflow would be, for steps that aren't part of a saved one.</summary>
    public const string Unsaved = "unsaved";
    public const int MaxName = 40;
    /// <summary>Of each kind, on one computer.</summary>
    public const int MaxNames = 16;

    /// <summary>What only the owner may ask for: a client can't choose it (L2-288 AC2).</summary>
    public static readonly string[] Prefixes = [Folder, SignIn, ToolServer];

    [GeneratedRegex(@"\A[A-Za-z0-9](?:[A-Za-z0-9 ._-]{0,38}[A-Za-z0-9])?\z")]
    private static partial Regex Name();

    public const string NameRule = "Use 1 to 40 letters, digits, spaces, dots, hyphens and underscores. Start and end with a letter or digit.";

    public static bool IsName(string? name) => name is not null && Name().IsMatch(name);

    /// <summary>"Photo library" and "photo-library" are the same name.</summary>
    public static string Key(string name)
    {
        var key = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
            if (char.IsAsciiLetterOrDigit(c)) key.Append(c);
            else if (key.Length > 0 && key[^1] != '-') key.Append('-');
        return key.ToString().Trim('-');
    }

    public static string Variable(string prefix, string name) => prefix + Key(name).Replace('-', '_').ToUpperInvariant();

    public static string WorkflowKey(Guid template) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(template.ToByteArray()))[..8];

    /// <summary>A capability in words, for the owner.</summary>
    public static string Describe(string capability)
    {
        if (capability.StartsWith("tier:", StringComparison.Ordinal) && Agents.ModelTiers.TryParse(capability["tier:".Length..], out var tier))
            return $"{Agents.ModelTiers.Label(tier)} model tier";
        if (capability.StartsWith("agent:", StringComparison.Ordinal)
            && capability.Split(':') is ["agent", var agentName, "tier", var slug]
            && Agents.ModelTiers.TryParse(slug, out var agentTier))
            return $"{agentName} {Agents.ModelTiers.Label(agentTier)} model tier";
        return capability.StartsWith(Folder, StringComparison.Ordinal) ? "the folder " + capability[Folder.Length..]
            : capability.StartsWith(ToolServer, StringComparison.Ordinal) ? "the tool server " + capability[ToolServer.Length..]
            : !capability.StartsWith(SignIn, StringComparison.Ordinal) ? capability
            : capability[SignIn.Length..].Split(':') is [var name, var workflow]
                ? $"the sign-in {name}, " + (workflow == Unsaved ? "for a saved workflow" : "allowed for this workflow")
                : "the sign-in " + capability[SignIn.Length..];
    }

    public static bool Restricted(string capability) => Prefixes.Any(p => capability.StartsWith(p, StringComparison.Ordinal));

    /// <summary>The names of one kind that a job asked for, as keys.</summary>
    public static IEnumerable<string> Asked(Jobs.JobDraft draft, string prefix) =>
        draft.RequiredCapabilities.Where(c => c.StartsWith(prefix, StringComparison.Ordinal)).Select(c => c[prefix.Length..]);
}

/// <summary>A folder that jobs may use. Without <see cref="Write"/> a job gets a copy.</summary>
public sealed record JobFolder(string Name, string Path, bool Write)
{
    public string Key => JobAccess.Key(Name);
}

/// <summary>A folder that Tutti doesn't accept. The message never has the path.</summary>
public sealed class JobFolderException(string message) : Exception(message);

/// <summary>The folders this computer offers to jobs (L2-288). They stay in its own database.</summary>
public sealed class JobFolders(NodeDatabase database, IDiskSpace disk, Redactor redactor, AccessRoom room)
{
    // The announcement fits a datagram. All other aliases remain available on this worker.
    public IEnumerable<string> Advertised
    {
        get
        {
            var names = new List<string>();
            foreach (var folder in All)
            {
                var name = JobAccess.Folder + folder.Key;
                if (room.Fits(JobAccess.Folder, names.Append(name))) names.Add(name);
            }
            return names;
        }
    }

    private readonly Lock _gate = new();
    private IReadOnlyList<JobFolder>? _folders;

    /// <summary>Raised after a change, so that the worker looks for jobs again.</summary>
    public event Action? Changed;

    public IReadOnlyList<JobFolder> All { get { lock (_gate) return _folders ??= Load(); } }

    private List<JobFolder> Load()
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT name, path, writable FROM job_folders ORDER BY key;";
        using var reader = cmd.ExecuteReader();
        var folders = new List<JobFolder>();
        while (reader.Read()) folders.Add(new(reader.GetString(0), reader.GetString(1), reader.GetBoolean(2)));
        redactor.CoverPaths(folders.Select(f => (f.Path, $"[folder {f.Name}]")));
        return folders;
    }

    public JobFolder Save(string name, string path, bool write, string? replaces = null)
    {
        if (!JobAccess.IsName(name)) throw new JobFolderException(JobAccess.NameRule);
        lock (_gate)
        {
            var key = JobAccess.Key(name);
            if (replaces is not null && JobAccess.Key(replaces) != key && All.Any(f => f.Key == key)) throw new JobFolderException("Another folder has this name.");
            var real = Check(path);
            using var db = database.Open();
            using var tx = db.BeginTransaction();
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                DELETE FROM job_folders WHERE key IN ($key, $was);
                INSERT INTO job_folders (key, name, path, writable) VALUES ($key, $name, $path, $write);
                """;
            cmd.Parameters.AddWithValue("$key", key);
            cmd.Parameters.AddWithValue("$was", replaces is null ? key : JobAccess.Key(replaces));
            cmd.Parameters.AddWithValue("$name", name);
            cmd.Parameters.AddWithValue("$path", real);
            cmd.Parameters.AddWithValue("$write", write);
            cmd.ExecuteNonQuery();
            tx.Commit();
            _folders = Load();
        }
        Changed?.Invoke();
        return All.Single(f => f.Key == JobAccess.Key(name));
    }

    public bool Remove(string name)
    {
        lock (_gate)
        {
            using var db = database.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "DELETE FROM job_folders WHERE key = $key;";
            cmd.Parameters.AddWithValue("$key", JobAccess.Key(name));
            if (cmd.ExecuteNonQuery() == 0) return false;
            _folders = Load();
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>The folder's real path, or why it can't be used (L2-288 AC4).</summary>
    public string Check(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) throw new JobFolderException("Enter the whole path of the folder.");
        string real;
        try
        {
            real = Real(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new JobFolderException("Tutti can't read this folder.");
        }
        return real;
    }

    /// <summary>Resolve the selected alias when execution starts.</summary>
    public string Open(JobFolder folder)
    {
        var real = Check(folder.Path);
        if (!Directory.Exists(real)) throw new JobFolderException("There is no such folder on this computer.");
        return real;
    }

    /// <summary>Copies a folder for one job. Copies omit links.</summary>
    public void Copy(string from, string to, CancellationToken ct)
    {
        var files = new FileSystemEnumerable<(string Path, long Length)>(from, static (ref FileSystemEntry e) => (e.ToFullPath(), e.Length), Everything)
        {
            ShouldIncludePredicate = static (ref FileSystemEntry e) => !e.IsDirectory && !IsLink(ref e),
            ShouldRecursePredicate = static (ref FileSystemEntry e) => !IsLink(ref e),
        }.ToList();
        if (files.Sum(f => f.Length) > disk.FreeBytes(to)) throw new JobFolderException("There isn't enough free space for a copy.");
        Directory.CreateDirectory(to);
        foreach (var (file, _) in files)
        {
            ct.ThrowIfCancellationRequested();
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
            File.SetAttributes(target, FileAttributes.Normal);
        }
    }

    private static readonly EnumerationOptions Everything = new() { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };

    // A cloud placeholder is a reparse point too, but no link.
    private static bool IsLink(ref FileSystemEntry entry) =>
        (entry.Attributes & FileAttributes.ReparsePoint) != 0 && entry.ToFileSystemInfo().LinkTarget is not null;

    /// <summary>The path with every link on the way replaced by where it leads.</summary>
    private static string Real(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var root = Path.GetPathRoot(full)!;
        var real = root;
        foreach (var part in full[root.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            real = Path.Combine(real, part);
            if (Directory.Exists(real) && new DirectoryInfo(real).ResolveLinkTarget(returnFinalTarget: true) is { } target) real = Path.TrimEndingDirectorySeparator(target.FullName);
        }
        return real;
    }
}
