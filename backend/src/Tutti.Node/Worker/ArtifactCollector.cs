using System.Text;
using Tutti.Node.Jobs;
using Tutti.Node.Security;

namespace Tutti.Node.Worker;

/// <summary>L2-096. The publication directory is an opt-in outbox, never a workspace search.</summary>
internal static class ArtifactCollector
{
    public const string EnvironmentVariable = "TUTTI_ARTIFACTS_DIR";
    public const string ExcludePattern = "/.tutti-artifacts-*/";
    public const int MaxFiles = 32;
    public const int MaxFile = 16 * 1024 * 1024;
    public const int MaxTotal = 32 * 1024 * 1024;

    public static string Prepare(string workspace)
    {
        // What an earlier attempt published in this checkout still counts (L2-274). Collect checks every file again.
        if (new DirectoryInfo(workspace).EnumerateDirectories(".tutti-artifacts-*")
            .Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0).MaxBy(d => d.CreationTimeUtc) is { } earlier) return earlier.FullName;
        var path = Path.Combine(workspace, $".tutti-artifacts-{Guid.NewGuid():N}");
        return Directory.CreateDirectory(path).FullName;
    }

    public static PublishedArtifact[] Collect(string directory, Redactor redactor, CancellationToken ct)
    {
        var folder = new DirectoryInfo(directory);
        if (!folder.Exists || (folder.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("The artifact directory is unavailable or linked.");
        var entries = folder.EnumerateFileSystemInfos().Take(MaxFiles + 1).ToArray();
        if (entries.Length > MaxFiles) throw new InvalidDataException("A job can publish at most 32 artifacts.");
        var files = new List<PublishedArtifact>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var remaining = MaxTotal;
        foreach (var entry in entries.OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            if (entry is not FileInfo file || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Artifacts must be regular files. Folders and links are not allowed.");
            var name = file.Name.Normalize();
            if (!ArtifactInfo.IsSafeName(name) || !names.Add(name) || redactor.Redact(name) != name)
                throw new InvalidDataException("An artifact name is unsafe or duplicated.");
            using var input = Adapters.PublishedFile.Open(file);
            var size = input.Length;
            if (size > MaxFile) throw new InvalidDataException("An artifact exceeds 16 MiB.");
            if (size > remaining) throw new InvalidDataException("The artifacts exceed 32 MiB in total.");
            var content = new byte[size];
            input.ReadExactly(content);
            if (input.ReadByte() != -1) throw new InvalidDataException("An artifact changed while it was being saved.");
            var text = Encoding.UTF8.GetString(content);
            if (redactor.MaskPaths(text) != text)
                throw new InvalidDataException("An artifact has the path of a folder on this computer. Use file names, or the folder's name, instead.");
            if (redactor.Redact(text) != text) throw new InvalidDataException("An artifact contains a credential.");
            remaining -= content.Length;
            files.Add(new(ArtifactInfo.Describe(Guid.NewGuid(), name, content), content));
        }
        return files.ToArray();
    }
}
