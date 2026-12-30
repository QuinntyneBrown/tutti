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


    public static string Prepare(string workspace, bool fresh = false)
    {
        // What an earlier attempt published in this checkout still counts (L2-274). Collect checks every file again.
        if (!fresh && new DirectoryInfo(workspace).EnumerateDirectories(".tutti-artifacts-*")
            .Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0).MaxBy(d => d.CreationTimeUtc) is { } earlier) return earlier.FullName;
        var path = Path.Combine(workspace, $".tutti-artifacts-{Guid.NewGuid():N}");
        return Directory.CreateDirectory(path).FullName;
    }

    public static async Task<PublishedArtifact[]> Collect(string directory, ArtifactLibrary library, Redactor redactor, List<string> staging, CancellationToken ct)
    {
        var folder = new DirectoryInfo(directory);
        if (!folder.Exists || (folder.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("The artifact directory is unavailable or linked.");
        var entries = folder.EnumerateFileSystemInfos().Take(MaxFiles + 1).ToArray();
        if (entries.Length > MaxFiles) throw new InvalidDataException("A job can publish at most 32 artifacts.");
        var files = new List<PublishedArtifact>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var remaining = library.TotalLimit;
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
            if (size > library.Limit) throw new InvalidDataException("An artifact exceeds the configured file size limit.");
            if (size > remaining) throw new InvalidDataException("The artifacts exceed the configured total size limit.");
            var id = Guid.NewGuid();
            var path = library.Stage(id);
            staging.Add(path);
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                var buffer = new byte[65536];
                while (target.Length < size)
                {
                    var length = (int)Math.Min(size - target.Length, buffer.Length);
                    await input.ReadExactlyAsync(buffer.AsMemory(0, length), ct);
                    await target.WriteAsync(buffer.AsMemory(0, length), ct);
                }
                if (input.ReadByte() != -1) throw new InvalidDataException("An artifact changed while it was being saved.");
            }
            var (_, digest) = await ArtifactLibrary.Inspect(path, redactor, ct);
            remaining -= size;
            files.Add(new(new ArtifactInfo(id, name, (int)size, digest), [], path));
        }
        return files.ToArray();
    }
}
