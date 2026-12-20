using Tutti.Node.Storage;

namespace Tutti.Node.Callbacks;

/// <summary>
/// The callback secrets of the jobs this computer took (L2-073, L2-048), in its own database and nowhere else: not in
/// the ledger, so never on a peer, and never in a log or an answer. Each has the delivery id its callback carries.
/// </summary>
public sealed class CallbackSecrets(NodeDatabase database, TimeProvider time)
{
    public const int MinLength = 16;
    public const int MaxLength = 256;

    public sealed record Entry(Guid JobId, string Secret, Guid DeliveryId);

    public void Remember(Guid jobId, string secret)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR REPLACE INTO callbacks (job_id, secret, delivery_id, created_at) VALUES ($job, $secret, $delivery, $now)";
        command.Parameters.AddWithValue("$job", jobId.ToString());
        command.Parameters.AddWithValue("$secret", secret);
        command.Parameters.AddWithValue("$delivery", Guid.NewGuid().ToString());
        command.Parameters.AddWithValue("$now", time.GetUtcNow().ToUnixTimeMilliseconds());
        command.ExecuteNonQuery();
    }

    public Entry? Find(Guid jobId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT secret, delivery_id FROM callbacks WHERE job_id = $job";
        command.Parameters.AddWithValue("$job", jobId.ToString());
        using var reader = command.ExecuteReader();
        return reader.Read() ? new Entry(jobId, reader.GetString(0), Guid.Parse(reader.GetString(1))) : null;
    }

    /// <summary>The jobs that have a secret here, so their callbacks can be sent after a restart.</summary>
    public IReadOnlyList<Guid> Jobs()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT job_id FROM callbacks";
        using var reader = command.ExecuteReader();
        var jobs = new List<Guid>();
        while (reader.Read()) jobs.Add(Guid.Parse(reader.GetString(0)));
        return jobs;
    }
}
