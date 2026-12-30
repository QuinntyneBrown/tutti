using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
using Tutti.Node.Worker;

namespace Tutti.Node.Jobs;

/// <summary>The only part of a published file in the replicated job result (L2-096).</summary>
public sealed record ArtifactInfo(Guid Id, string Name, int Size, string Sha256)
{
    public static ArtifactInfo Describe(Guid id, string name, byte[] bytes) =>
        new(id, name, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));

    public static bool IsSafeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name[0] == '.' || name[^1] == '.' || name.Trim() != name ||
            Encoding.UTF8.GetByteCount(name) > 255 || !name.IsNormalized() ||
            name.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0) return false;
        foreach (var rune in name.EnumerateRunes())
            if (Rune.IsControl(rune) || Rune.GetUnicodeCategory(rune) == System.Globalization.UnicodeCategory.Format) return false;
        // A download may be saved on Windows even when a different platform produced it.
        var stem = name.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") &&
            !(stem.Length == 4 && stem[..3] is "COM" or "LPT" && stem[3] is >= '0' and <= '9' or '¹' or '²' or '³');
    }

    internal static bool IsValidIndex(IReadOnlyList<ArtifactInfo> files, IConfiguration? configuration)
    {
        if (files.Count is 0 or > ArtifactCollector.MaxFiles) return false;
        var maxFile = ArtifactLibrary.FileLimit(configuration);
        var remaining = ArtifactLibrary.AggregateLimit(configuration);
        var ids = new HashSet<Guid>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            if (file is null || file.Id == Guid.Empty || !ids.Add(file.Id) ||
                !IsSafeName(file.Name) || !names.Add(file.Name) ||
                file.Size < 0 || file.Size > maxFile || file.Size > remaining ||
                file.Sha256 is not { Length: 64 } || !file.Sha256.All(char.IsAsciiHexDigitLower)) return false;
            remaining -= file.Size;
        }
        return true;
    }

    public bool Matches(byte[] bytes) =>
        Size == bytes.Length && Sha256 == Convert.ToHexStringLower(SHA256.HashData(bytes));
}

internal sealed record PublishedArtifact(ArtifactInfo Info, byte[] Content, string? Staged = null);

internal sealed class ArtifactStore(NodeDatabase database)
{
    public static IReadOnlyList<ArtifactInfo> List(JobState job) =>
        job.Result?.Artifacts is { Count: > 0 } files ? files : SavedJson(job) is { } result ? [result.Info] : [];

    public static void Save(ArtifactLibrary library, SqliteConnection connection, SqliteTransaction tx, JobState job, Guid node, IReadOnlyList<PublishedArtifact> files)
    {
        var jobId = job.JobId;
        var now = DateTimeOffset.UtcNow;
        var workflow = WorkflowFor(connection, tx, jobId);
        foreach (var file in files)
        {
            var info = file.Info;
            ArtifactLibrary.Write(connection, tx, new LibraryFile(info.Id, info.Id, node, info.Name, "", "application/octet-stream",
                info.Size, info.Sha256, now, now, JobId: jobId, WorkflowId: workflow, LocalOnly: job.Draft.LocalOnly));
            // @remove-when tutti-peers drops nodes that pull artifacts through the original SQLite block protocol.
            // Older peers pull small files through the original SQLite block protocol.
            if (info.Size > ArtifactCollector.MaxFile) continue;
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO job_artifacts(job_id,artifact_id,content) VALUES ($job,$id,$bytes)";
            cmd.Parameters.AddWithValue("$job", jobId.ToString());
            cmd.Parameters.AddWithValue("$id", file.Info.Id.ToString());
            cmd.Parameters.AddWithValue("$bytes", File.ReadAllBytes(library.Location(info.Id)));
            cmd.ExecuteNonQuery();
        }
    }

    internal static Guid? WorkflowFor(SqliteConnection connection, SqliteTransaction? tx, Guid job)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT id FROM workflow_runs WHERE instr(jobs,$job)>0 LIMIT 1";
        cmd.Parameters.AddWithValue("$job", job.ToString());
        return Guid.TryParse(cmd.ExecuteScalar() as string, out var id) ? id : null;
    }

    public byte[]? Read(Guid jobId, Guid fileId, int offset = 0, int length = ArtifactCollector.MaxFile)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: true);
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT rowid FROM job_artifacts WHERE job_id=$job AND artifact_id=$id";
        cmd.Parameters.AddWithValue("$job", jobId.ToString());
        cmd.Parameters.AddWithValue("$id", fileId.ToString());
        if (cmd.ExecuteScalar() is not long row) return null;
        // Read just the requested block. Avoid materializing the whole file for each offset.
        using var blob = new SqliteBlob(db, "job_artifacts", "content", row, readOnly: true);
        if (offset > blob.Length) return null;
        blob.Position = offset;
        var bytes = new byte[Math.Min(length, blob.Length - offset)];
        blob.ReadExactly(bytes);
        return bytes;
    }

    // Earlier workflows often saved a JSON document as their text answer. The redacted
    // answer is already durable on every node. Accept only a single complete object or array.
    public static PublishedArtifact? SavedJson(JobState job)
    {
        if (job.Status != JobStatus.Succeeded || job.Result?.Artifacts is { Count: > 0 } || job.Result?.Output is not { } value) return null;
        string json;
        if (value.ValueKind == JsonValueKind.String)
        {
            json = value.GetString()!;
            // Workflow text always comes from the answer file. For older standalone jobs
            // a copy of the log tail with no source information is ambiguous. Leave it out.
            if (job.Result.OutputFromSummary == true ||
                job.Result.OutputFromSummary is null && json == job.Result.Summary && job.Draft.DedupKey != $"workflow:{job.JobId:N}")
                return null;
            if (json.AsSpan().TrimStart() is not ['{' or '[', ..]) return null;
            try { using var document = JsonDocument.Parse(json); }
            catch (JsonException) { return null; }
        }
        else if (value.ValueKind is JsonValueKind.Array or JsonValueKind.Object) json = value.GetRawText();
        else return null;
        var bytes = Encoding.UTF8.GetBytes(json);
        return new(ArtifactInfo.Describe(job.JobId, "result.json", bytes), bytes);
    }
}
