using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Factory;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowTemplate(Guid Id, WorkflowDefinition Definition, int Revision);
public sealed record WorkflowTemplateVersion(Guid Id, WorkflowDefinition Definition, int Revision, DateTimeOffset SavedAt);
public sealed record WorkflowTemplateSummary(Guid Id, string Title, int Count, int Revision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPauses = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasWorkflows = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPreviousVersion = false)
{
    /// <summary>The latest run that was started from it and when that was (L2-294); null when it never ran.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorkflowTemplateRun? LastRun { get; init; }
}
public sealed record WorkflowTemplateRun(Guid Id, DateTimeOffset CreatedAt, string Status);

/// <summary>Local definitions only. Template changes never record a ledger event (L2-091, L2-343).</summary>
public sealed class WorkflowTemplates(NodeDatabase database, CurrentFactory factory, TimeProvider time)
{
    public IReadOnlyList<WorkflowTemplateSummary> List()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, json_extract(definition, '$.title'), json_array_length(definition, '$.cards'), revision,
                EXISTS (SELECT 1 FROM json_each(definition, '$.cards') WHERE json_extract(value, '$.kind') = 'pause'),
                EXISTS (SELECT 1 FROM json_each(definition, '$.cards') WHERE json_extract(value, '$.kind') = 'workflow'),
                EXISTS (SELECT 1 FROM workflow_template_versions v WHERE v.template_id = workflow_templates.id)
            FROM workflow_templates ORDER BY 2 COLLATE NOCASE, id;
            """;
        using var reader = cmd.ExecuteReader();
        var items = new List<WorkflowTemplateSummary>();
        while (reader.Read())
            items.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetInt32(2),
                reader.GetInt32(3), reader.GetBoolean(4), reader.GetBoolean(5), reader.GetBoolean(6)));
        return items;
    }

    /// <summary>Marks steps that ask for a sign-in with the saved workflow that they are part of, or refuses (L2-289 AC3).</summary>
    public WorkflowDefinition Mark(WorkflowDefinition definition) =>
        !WorkflowSignIns.Asks(definition) ? WorkflowSignIns.Mark(definition, null)
        : WorkflowSignIns.Mark(definition, Find(definition));

    /// <summary>The saved workflow with these steps.</summary>
    public Guid Find(WorkflowDefinition definition) =>
        List().Select(t => Get(t.Id)).FirstOrDefault(t => t is not null && WorkflowSignIns.Same(t.Definition, definition))?.Id
        ?? throw new WorkflowException("Save this workflow first. Only a saved workflow, without unsaved changes, can use a sign-in.");

    public WorkflowTemplate? Get(Guid id)
    {
        using var connection = database.Open();
        return TemplateTable.Read<WorkflowDefinition>(connection, "workflow_templates", id, WorkflowDefinition.Json) is { } found
            ? new(id, found.Definition, found.Revision) : null;
    }

    public WorkflowTemplate Save(WorkflowTemplate template)
    {
        if (template.Id == Guid.Empty || template.Definition is null || template.Revision < 0)
            throw new WorkflowException("Check the template ID, definition and revision.");
        template = template with { Definition = WorkflowSignIns.Mark(template.Definition, null) };
        template.Definition.Plan();
        WorkflowParameters.Validate(template.Definition);
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        var revision = TemplateTable.Save(database, factory, "workflow_templates", template.Id, template.Definition, template.Revision, WorkflowDefinition.Json,
            (connection, tx, priorRevision, priorDefinition) => ArchiveVersion(connection, tx, template.Id, priorRevision, priorDefinition, now));
        return template with { Revision = revision };
    }

    /// <summary>The most recently archived previous revision of a template (L2-343 AC6).</summary>
    public WorkflowTemplateVersion? PreviousVersion(Guid id)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT definition, revision, saved_at FROM workflow_template_versions
            WHERE template_id = $id ORDER BY revision DESC LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        var def = JsonSerializer.Deserialize<WorkflowDefinition>(reader.GetString(0), WorkflowDefinition.Json)!;
        return new(id, def, reader.GetInt32(1), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2)));
    }

    /// <summary>Restores the most recently archived previous revision as <c>expectedRevision + 1</c> (L2-343 AC6).</summary>
    public WorkflowTemplate? Revert(Guid id, int expectedRevision)
    {
        var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
        if (id == Guid.Empty || expectedRevision < 1)
            throw new WorkflowException("Check the template ID and revision.");
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);

        var current = TemplateTable.Read<WorkflowDefinition>(connection, "workflow_templates", id, WorkflowDefinition.Json, tx);
        if (current is null) return null;
        if (current.Value.Revision != expectedRevision)
            throw new WorkflowException("This template changed. Reopen it or save a new copy.", conflict: true);

        string? previousJson;
        using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                SELECT definition FROM workflow_template_versions
                WHERE template_id = $id ORDER BY revision DESC LIMIT 1;
                """;
            cmd.Parameters.AddWithValue("$id", id.ToString());
            previousJson = cmd.ExecuteScalar() as string;
        }
        if (previousJson is null) return null;

        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        var currentJson = JsonSerializer.Serialize(current.Value.Definition, WorkflowDefinition.Json);
        ArchiveVersion(connection, tx, id, current.Value.Revision, currentJson, now);
        var nextRevision = checked(expectedRevision + 1);
        TemplateTable.Write(connection, tx, "workflow_templates", id, previousJson, nextRevision);
        tx.Commit();

        var restored = JsonSerializer.Deserialize<WorkflowDefinition>(previousJson, WorkflowDefinition.Json)!;
        return new(id, restored, nextRevision);
    }

    public void Delete(Guid id, int revision)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM workflow_templates WHERE id = $id AND revision = $revision;";
            cmd.Parameters.AddWithValue("$id", id.ToString());
            cmd.Parameters.AddWithValue("$revision", revision);
            if (cmd.ExecuteNonQuery() != 1)
                throw new WorkflowException("This template changed. Reload the list.", conflict: true);
        }
        using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM workflow_template_versions WHERE template_id = $id;";
            cmd.Parameters.AddWithValue("$id", id.ToString());
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private static void ArchiveVersion(SqliteConnection connection, SqliteTransaction tx, Guid id, int revision, string serialized, long now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT OR REPLACE INTO workflow_template_versions (template_id, revision, definition, saved_at)
            VALUES ($id, $revision, $definition, $savedAt);
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$revision", revision);
        cmd.Parameters.AddWithValue("$definition", serialized);
        cmd.Parameters.AddWithValue("$savedAt", now);
        cmd.ExecuteNonQuery();
    }
}
