using System.Threading.Channels;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

internal sealed record WorkflowNotification(Guid RunId, int CardId, string Title, bool Decides = false);

/// <summary>The pause row is also the durable email queue. A delivery can only update the email state.</summary>
public sealed class WorkflowNotifications(NodeDatabase database)
{
    // SQLite holds every notification. One wake-up is enough for the dispatcher to drain them all.
    private readonly Channel<bool> _ready = Channel.CreateBounded<bool>(1);
    internal void Wake() => _ready.Writer.TryWrite(true);
    internal ValueTask<bool> WaitAsync(CancellationToken ct) => _ready.Reader.ReadAsync(ct);

    internal void Recover()
    {
        // The server may already have accepted the message when this node stopped. Never resend silently.
        using var connection = database.Open();
        NodeDatabase.Execute(connection, "UPDATE workflow_pauses SET email = 'Failed' WHERE email = 'Sending';");
        NodeDatabase.Execute(connection, "UPDATE workflow_events SET email = 'Failed' WHERE email = 'Sending';");
    }

    internal WorkflowNotification? Claim()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE workflow_pauses SET email = 'Sending'
            WHERE rowid = (SELECT rowid FROM workflow_pauses WHERE status = 'Paused' AND email = 'Pending'
                           ORDER BY rowid LIMIT 1)
            RETURNING run_id, card_id, (SELECT title FROM workflow_runs WHERE id = run_id),
                (SELECT json_extract(c.value, '$.decision') IS NOT NULL FROM workflow_runs r, json_each(r.definition, '$.cards') c
                 WHERE r.id = run_id AND json_extract(c.value, '$.id') = card_id);
            """;
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? new(Guid.Parse(reader.GetString(0)), reader.GetInt32(1), reader.GetString(2), reader.GetBoolean(3)) : null;
    }

    internal bool StillPaused(WorkflowNotification item)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT 1 FROM workflow_pauses WHERE run_id = $run AND card_id = $card
              AND status = 'Paused' AND email = 'Sending';
            """;
        cmd.Parameters.AddWithValue("$run", item.RunId.ToString());
        cmd.Parameters.AddWithValue("$card", item.CardId);
        return cmd.ExecuteScalar() is not null;
    }

    internal void Finish(WorkflowNotification item, string result)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE workflow_pauses SET email = $result WHERE run_id = $run AND card_id = $card AND email = 'Sending';
            """;
        cmd.Parameters.AddWithValue("$run", item.RunId.ToString());
        cmd.Parameters.AddWithValue("$card", item.CardId);
        cmd.Parameters.AddWithValue("$result", result);
        cmd.ExecuteNonQuery();
    }

    internal void Retry(Guid runId, int cardId)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE workflow_pauses SET email = 'Pending' WHERE run_id = $run AND card_id = $card
              AND status = 'Paused' AND email IN ('Missing', 'Failed');
            """;
        cmd.Parameters.AddWithValue("$run", runId.ToString());
        cmd.Parameters.AddWithValue("$card", cardId);
        if (cmd.ExecuteNonQuery() != 1)
            throw new WorkflowException("This pause has no email to retry.", conflict: true);
        Wake();
    }
}
