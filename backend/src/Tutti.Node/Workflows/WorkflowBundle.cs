using System.Text.Json;
using Tutti.Node.Api;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>Install the local example once per deployment, before owner requests can race it.</summary>
internal static class WorkflowBundle
{
    internal static void Install(NodeDatabase database, string version)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT version, template_id, revision FROM workflow_bundle";
        Guid? previous = null;
        var installedRevision = 0;
        using (var reader = cmd.ExecuteReader())
        {
            if (reader.Read())
            {
                if (reader.GetString(0) == version) return;
                previous = Guid.Parse(reader.GetString(1));
                installedRevision = reader.GetInt32(2);
            }
        }

        using var stream = typeof(WorkflowBundle).Assembly.GetManifestResourceStream("Tutti.SoftwareDevelopment.json")
            ?? throw new InvalidOperationException("Missing Software Development template.");
        var definition = WorkflowSignIns.Mark(WorkflowFileEndpoints.ReadBundle(stream), null);
        var json = WorkflowDefinition.Json;
        var bundled = JsonSerializer.Serialize(definition, json);
        cmd.CommandText = """
            SELECT id FROM workflow_templates WHERE json_extract(definition, '$.title') = $title
            ORDER BY id = $previous DESC, id LIMIT 1
            """;
        cmd.Parameters.AddWithValue("$title", definition.Title);
        cmd.Parameters.AddWithValue("$previous", previous.ToString());
        var id = cmd.ExecuteScalar() is string value ? Guid.Parse(value) : Guid.NewGuid();
        var existing = TemplateTable.Read<WorkflowDefinition>(db, "workflow_templates", id, json, tx);
        var revision = existing?.Revision ?? 0;
        if (existing is null || JsonSerializer.Serialize(existing.Value.Definition, json) != bundled)
        {
            if (existing is { } local && (id != previous || revision != installedRevision))
            {
                var copy = local.Definition with { Title = $"{definition.Title} (local copy, revision {revision})" };
                TemplateTable.Write(db, tx, "workflow_templates", Guid.NewGuid(), JsonSerializer.Serialize(copy, json), 1);
            }
            revision = checked(revision + 1);
            TemplateTable.Write(db, tx, "workflow_templates", id, bundled, revision);
        }

        cmd.CommandText = "INSERT OR REPLACE INTO workflow_bundle VALUES (1, $version, $id, $revision)";
        cmd.Parameters.AddWithValue("$version", version);
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$revision", revision);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
}
