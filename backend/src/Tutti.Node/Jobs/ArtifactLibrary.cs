using System.Security.Cryptography;
using System.Text.Json;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Jobs;

internal sealed record LibraryFile(Guid Id, Guid Version, Guid Node, string Name, string Description,
    string ContentType, long Size, string Sha256, DateTimeOffset Created, DateTimeOffset Updated,
    bool Deleted = false, Guid? JobId = null, Guid? WorkflowId = null, bool LocalOnly = false)
{
    public string Path => $"/artifacts/{Id}/content";
}

internal sealed class ArtifactLibrary(NodeDatabase database, CurrentNode local, Redactor redactor, IConfiguration configuration)
{
    public long Limit => Math.Clamp(configuration.GetValue<long?>("Tutti:Artifacts:MaxBytes") ?? 1L << 30, 1, int.MaxValue);
    private string Folder => Path.Combine(Path.GetDirectoryName(database.Path)!, "artifacts");
    public string Location(Guid version) => Path.Combine(Folder, version.ToString("N"));
    public bool Valid(string name, string description) => ArtifactInfo.IsSafeName(name) && description.Length <= 2048 &&
        redactor.Redact(name) == name && redactor.Redact(description) == description;

    public List<LibraryFile> Records(Guid? id = null)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT metadata FROM artifact_library" + (id is null ? "" : " WHERE id=$id");
        if (id is not null) cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        var rows = new List<LibraryFile>();
        while (reader.Read()) rows.Add(JsonSerializer.Deserialize<LibraryFile>(reader.GetString(0))!);
        return rows;
    }

    public static LibraryFile? Latest(IEnumerable<LibraryFile> versions)
    {
        var first = versions.OrderByDescending(f => f.Deleted).ThenByDescending(f => f.Updated).ThenByDescending(f => f.Version).FirstOrDefault();
        return first is { Deleted: false } ? first : null;
    }

    public LibraryFile? Find(Guid id, Guid? version = null)
    {
        var rows = Records(id);
        var latest = Latest(rows);
        return latest is null || version is null ? latest : rows.Find(f => f.Version == version);
    }

    public LibraryFile? ByVersion(Guid version)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT metadata FROM artifact_library WHERE version=$version";
        cmd.Parameters.AddWithValue("$version", version.ToString());
        return cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<LibraryFile>(json) : null;
    }

    public void Merge(LibraryFile row)
    {
        if (row.LocalOnly || row.Version == Guid.Empty || row.Id == Guid.Empty || row.Size is < 0 or > int.MaxValue ||
            row.Sha256 is not { Length: 64 } || !row.Sha256.All(char.IsAsciiHexDigitLower) ||
            row.Name is null || row.Description is null || !Valid(row.Name, row.Description)) return;
        var old = ByVersion(row.Version);
        if (old != null && (old.LocalOnly || old.Deleted || old.Id != row.Id || old.Sha256 != row.Sha256 ||
            !row.Deleted && old.Updated >= row.Updated)) return;
        if (Records(row.Id).Any(f => f.LocalOnly || f.Deleted)) return;
        Save(row);
    }

    public void Save(LibraryFile file)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO artifact_library VALUES ($version,$id,$data)";
        cmd.Parameters.AddWithValue("$version", file.Version.ToString());
        cmd.Parameters.AddWithValue("$id", file.Id.ToString());
        cmd.Parameters.AddWithValue("$data", JsonSerializer.Serialize(file));
        cmd.ExecuteNonQuery();
        if (file.Deleted)
            foreach (var row in Records(file.Id)) File.Delete(Location(row.Version));
    }

    public async Task<LibraryFile> Upload(Stream body, string name, string type, LibraryFile? previous, CancellationToken ct)
    {
        var version = Guid.NewGuid();
        Directory.CreateDirectory(Folder);
        var temp = Location(version) + ".part";
        try
        {
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                var buffer = new byte[65536];
                int count;
                while ((count = await body.ReadAsync(buffer, ct)) > 0)
                {
                    if (output.Length + count > Limit) throw new BadHttpRequestException("File too large", 413);
                    await output.WriteAsync(buffer.AsMemory(0, count), ct);
                }
            }
            var (size, digest) = await Inspect(temp, redactor, ct);
            var now = DateTimeOffset.UtcNow;
            var file = new LibraryFile(previous?.Id ?? Guid.NewGuid(), version, local.Identity!.NodeId, name,
                previous?.Description ?? "", type.Length <= 128 ? type : "application/octet-stream", size, digest, previous?.Created ?? now, now,
                JobId: previous?.JobId, WorkflowId: previous?.WorkflowId, LocalOnly: previous?.LocalOnly ?? false);
            File.Move(temp, Location(version));
            try { Save(file); }
            catch { File.Delete(Location(version)); throw; }
            return file;
        }
        finally { File.Delete(temp); }
    }

    public static async Task<(long Size, string Digest)> Inspect(string path, Redactor redactor, CancellationToken ct)
    {
        await using var input = File.OpenRead(path);
        var digest = Convert.ToHexStringLower(await SHA256.HashDataAsync(input, ct));
        input.Position = 0;
        using var reader = new StreamReader(input);
        var buffer = new char[65536];
        var carry = "";
        int count;
        while ((count = await reader.ReadAsync(buffer, ct)) > 0)
        {
            var text = carry + new string(buffer, 0, count);
            if (redactor.Redact(text) != text) throw new InvalidDataException("File contains a credential or private path.");
            carry = text[Math.Max(0, text.Length - 4096)..];
        }
        return (input.Length, digest);
    }
}
