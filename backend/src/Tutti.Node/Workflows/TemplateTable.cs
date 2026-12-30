using System.Text.Json;
using Microsoft.Data.Sqlite;
using Tutti.Node.Factory;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>
/// Shared local-only SQLite template storage with optimistic revision concurrency, idempotent identical retries,
/// and factory membership checks. Used by both workflow templates and job templates (L2-091, L2-314).
/// </summary>
internal static class TemplateTable
{
    public static (T Definition, int Revision)? Read<T>(SqliteConnection connection, string table, Guid id, JsonSerializerOptions json, SqliteTransaction? tx = null)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"SELECT definition, revision FROM {table} WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        return reader.Read()
            ? (JsonSerializer.Deserialize<T>(reader.GetString(0), json)!, reader.GetInt32(1))
            : null;
    }

    public static int Save<T>(NodeDatabase database, CurrentFactory factory, string table, Guid id, T definition, int revision, JsonSerializerOptions json,
        Action<SqliteConnection, SqliteTransaction, int, string>? onReplace = null)
    {
        var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
        if (id == Guid.Empty || definition is null || revision < 0)
            throw new WorkflowException("Check the template ID, definition and revision.");
        var serialized = JsonSerializer.Serialize(definition, json);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);

        var existing = Read<T>(connection, table, id, json, tx);
        if (existing is { } found && JsonSerializer.Serialize(found.Definition, json) == serialized)
            return found.Revision; // Same save retried after a lost response.
        if ((existing?.Revision ?? 0) != revision)
            throw new WorkflowException("This template changed. Reopen it or save a new copy.", conflict: true);

        if (existing is { } prior && onReplace is not null)
            onReplace(connection, tx, prior.Revision, JsonSerializer.Serialize(prior.Definition, json));

        var nextRevision = checked(revision + 1);
        Write(connection, tx, table, id, serialized, nextRevision);
        tx.Commit();
        return nextRevision;
    }

    internal static void Write(SqliteConnection connection, SqliteTransaction tx, string table, Guid id, string serialized, int nextRevision)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"""
            INSERT INTO {table} (id, definition, revision) VALUES ($id, $definition, $revision)
            ON CONFLICT(id) DO UPDATE SET definition = excluded.definition, revision = excluded.revision;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$definition", serialized);
        cmd.Parameters.AddWithValue("$revision", nextRevision);
        cmd.ExecuteNonQuery();
    }

    public static void Delete(NodeDatabase database, string table, Guid id, int revision)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"DELETE FROM {table} WHERE id = $id AND revision = $revision;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$revision", revision);
        if (cmd.ExecuteNonQuery() != 1)
            throw new WorkflowException("This template changed. Reload the list.", conflict: true);
    }
}
