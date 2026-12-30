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

public sealed class ArtifactLibrary(NodeDatabase database, CurrentNode local, Redactor redactor, IConfiguration configuration)
{
    internal static long FileLimit(IConfiguration? config) =>
        Math.Clamp(config?.GetValue<long?>("Tutti:Artifacts:MaxBytes") ?? 1L << 30, 1, int.MaxValue);
    internal static long AggregateLimit(IConfiguration? config) =>
        config?.GetValue<long?>("Tutti:Artifacts:MaxTotalBytes") ?? 2L << 30;
    internal long Limit => FileLimit(configuration);
    private string Folder => Path.Combine(Path.GetDirectoryName(database.Path)!, "artifacts");
    internal long TotalLimit => AggregateLimit(configuration);
    internal string Stage(Guid version)
    {
        Directory.CreateDirectory(Folder);
        return Location(version) + ".part";
    }
    internal string Location(Guid version) => Path.Combine(Folder, version.ToString("N"));
    internal bool Valid(string name, string description) => ArtifactInfo.IsSafeName(name) && description.Length <= 2048 &&
        redactor.Redact(name) == name && redactor.Redact(description) == description;

    internal IEnumerable<(Guid Job, Guid File)> Unindexed()
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT jobs.job_id, json_extract(file.value,'$.id')
            FROM jobs, json_each(jobs.state,'$.result.artifacts') file
            WHERE NOT EXISTS (SELECT 1 FROM artifact_library WHERE id=json_extract(file.value,'$.id'))
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            if (Guid.TryParse(reader.GetString(0), out var job) && Guid.TryParse(reader.GetString(1), out var id))
                yield return (job, id);
    }

    internal Guid? Workflow(Guid job)
    {
        using var db = database.Open();
        return ArtifactStore.WorkflowFor(db, null, job);
    }

    // A remote producer may not have the owning workflow. Resolve its title on the
    // viewing computer and keep titles out of the replicated catalog.
    internal IEnumerable<(LibraryFile File, string Titles)> Searchable()
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT a.metadata, j.title, w.id, w.title
            FROM artifact_library a
            LEFT JOIN jobs j ON j.job_id=json_extract(a.metadata,'$.JobId')
            LEFT JOIN workflow_runs w ON w.id=coalesce(json_extract(a.metadata,'$.WorkflowId'),
                (SELECT id FROM workflow_runs WHERE j.job_id IS NOT NULL AND instr(jobs, j.job_id)>0 LIMIT 1))
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var file = JsonSerializer.Deserialize<LibraryFile>(reader.GetString(0))!;
            if (Guid.TryParse(reader[2].ToString(), out var run)) file = file with { WorkflowId = run };
            yield return (file, $"{reader[1]} {reader[3]}");
        }
    }

    internal List<LibraryFile> Records(Guid? id = null)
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

    internal static LibraryFile? Latest(IEnumerable<LibraryFile> versions)
    {
        var first = versions.OrderByDescending(f => f.Deleted).ThenByDescending(f => f.Updated).ThenByDescending(f => f.Version).FirstOrDefault();
        return first is { Deleted: false } ? first : null;
    }

    internal LibraryFile? Find(Guid id, Guid? version = null)
    {
        var rows = Records(id);
        var latest = Latest(rows);
        return latest is null || version is null ? latest : rows.Find(f => f.Version == version);
    }

    internal LibraryFile? ByVersion(Guid version)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT metadata FROM artifact_library WHERE version=$version";
        cmd.Parameters.AddWithValue("$version", version.ToString());
        return cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<LibraryFile>(json) : null;
    }

    internal void Merge(LibraryFile row)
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

    internal static void Write(Microsoft.Data.Sqlite.SqliteConnection db, Microsoft.Data.Sqlite.SqliteTransaction? tx, LibraryFile file)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR REPLACE INTO artifact_library VALUES ($version,$id,$data)";
        cmd.Parameters.AddWithValue("$version", file.Version.ToString());
        cmd.Parameters.AddWithValue("$id", file.Id.ToString());
        cmd.Parameters.AddWithValue("$data", JsonSerializer.Serialize(file));
        cmd.ExecuteNonQuery();
    }

    internal void Save(LibraryFile file)
    {
        using var db = database.Open();
        Write(db, null, file);
        if (!file.Deleted) return;
        foreach (var row in Records(file.Id)) File.Delete(Location(row.Version));
        using var delete = db.CreateCommand();
        delete.CommandText = "DELETE FROM job_artifacts WHERE artifact_id=$id";
        delete.Parameters.AddWithValue("$id", file.Id.ToString());
        delete.ExecuteNonQuery();
    }

    internal async Task<LibraryFile> Upload(Stream body, string name, string type, LibraryFile? previous, CancellationToken ct)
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

    internal static async Task<(long Size, string Digest)> Inspect(string path, Redactor redactor, CancellationToken ct)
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
            if (redactor.MaskPaths(text) != text) throw new InvalidDataException("An artifact has the path of a folder on this computer. Use file names, or the folder's name, instead.");
            if (redactor.Redact(text) != text) throw new InvalidDataException("An artifact contains a credential.");
            carry = text[Math.Max(0, text.Length - 4096)..];
        }
        return (input.Length, digest);
    }
}
