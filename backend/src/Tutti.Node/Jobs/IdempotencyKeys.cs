using System.Text.RegularExpressions;
using Tutti.Node.Storage;

namespace Tutti.Node.Jobs;

/// <summary>What a client sent with <c>Idempotency-Key</c> (L2-068): its client, the key and a hash of the body.</summary>
public sealed record IdempotencyRequest(Guid ClientId, string Key, string BodyHash);

/// <summary>
/// The keys this computer's clients sent with <c>POST /api/jobs</c> (L2-068), kept in the node's database for 24 h,
/// so they survive a restart. A client's keys never meet another's: the client is part of the key. Rows older than
/// <see cref="Ttl"/> count as absent and are deleted as new keys are written.
/// </summary>
public sealed partial class IdempotencyKeys(NodeDatabase database, TimeProvider time)
{
    public static readonly TimeSpan Ttl = TimeSpan.FromHours(24);
    public const string Header = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotency-Replayed";

    public sealed record KeyRecord(Guid JobId, string BodyHash, DateTimeOffset CreatedAt);

    /// <summary>1–128 characters from A–Z, a–z, 0–9, '.', '_', ':' and '-' (L2-068 AC6).</summary>
    public static bool IsValid(string key) => KeyPattern().IsMatch(key);

    [GeneratedRegex("^[A-Za-z0-9._:-]{1,128}$")]
    private static partial Regex KeyPattern();

    public KeyRecord? Find(Guid clientId, string key)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT job_id, body_hash, created_at FROM idempotency_keys WHERE client_id = $client AND key = $key AND created_at > $cutoff";
        command.Parameters.AddWithValue("$client", clientId.ToString());
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$cutoff", Cutoff());
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new KeyRecord(Guid.Parse(reader.GetString(0)), reader.GetString(1), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2)))
            : null;
    }

    /// <summary>Keeps <paramref name="key"/> for <paramref name="jobId"/>, replacing an expired record, and sweeps expired ones.</summary>
    public void Remember(Guid clientId, string key, string bodyHash, Guid jobId)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        using (var sweep = connection.CreateCommand())
        {
            sweep.Transaction = transaction;
            sweep.CommandText = "DELETE FROM idempotency_keys WHERE created_at <= $cutoff";
            sweep.Parameters.AddWithValue("$cutoff", Cutoff());
            sweep.ExecuteNonQuery();
        }
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT OR REPLACE INTO idempotency_keys (client_id, key, body_hash, job_id, created_at)
                VALUES ($client, $key, $hash, $job, $now)
                """;
            insert.Parameters.AddWithValue("$client", clientId.ToString());
            insert.Parameters.AddWithValue("$key", key);
            insert.Parameters.AddWithValue("$hash", bodyHash);
            insert.Parameters.AddWithValue("$job", jobId.ToString());
            insert.Parameters.AddWithValue("$now", time.GetUtcNow().ToUnixTimeMilliseconds());
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    private long Cutoff() => (time.GetUtcNow() - Ttl).ToUnixTimeMilliseconds();
}
