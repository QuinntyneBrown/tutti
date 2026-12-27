using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Factory;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

public sealed record WorkflowTemplate(Guid Id, WorkflowDefinition Definition, int Revision);
public sealed record WorkflowTemplateSummary(Guid Id, string Title, int Count, int Revision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPauses = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasWorkflows = false)
{
    /// <summary>The latest run that was started from it and when that was (L2-294); null when it never ran.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorkflowTemplateRun? LastRun { get; init; }
}
public sealed record WorkflowTemplateRun(Guid Id, DateTimeOffset CreatedAt, string Status);

/// <summary>Local definitions only. Template changes never record a ledger event (L2-091).</summary>
public sealed class WorkflowTemplates(NodeDatabase database, CurrentFactory factory)
{
    public IReadOnlyList<WorkflowTemplateSummary> List()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, json_extract(definition, '$.title'), json_array_length(definition, '$.cards'), revision,
                EXISTS (SELECT 1 FROM json_each(definition, '$.cards') WHERE json_extract(value, '$.kind') = 'pause'),
                EXISTS (SELECT 1 FROM json_each(definition, '$.cards') WHERE json_extract(value, '$.kind') = 'workflow')
            FROM workflow_templates ORDER BY 2 COLLATE NOCASE, id;
            """;
        using var reader = cmd.ExecuteReader();
        var items = new List<WorkflowTemplateSummary>();
        while (reader.Read())
            items.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetInt32(2),
                reader.GetInt32(3), reader.GetBoolean(4), reader.GetBoolean(5)));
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
        return Read(connection, id);
    }

    private static WorkflowTemplate? Read(SqliteConnection connection, Guid id, SqliteTransaction? tx = null)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT definition, revision FROM workflow_templates WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        return reader.Read()
            ? new(id, JsonSerializer.Deserialize<WorkflowDefinition>(reader.GetString(0), WorkflowDefinition.Json)!, reader.GetInt32(1))
            : null;
    }

    public WorkflowTemplate Save(WorkflowTemplate template)
    {
        var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
        if (template.Id == Guid.Empty || template.Definition is null || template.Revision < 0)
            throw new WorkflowException("Check the template ID, definition and revision.");
        template = template with { Definition = WorkflowSignIns.Mark(template.Definition, null) };
        template.Definition.Plan();
        WorkflowParameters.Validate(template.Definition);
        var json = JsonSerializer.Serialize(template.Definition, WorkflowDefinition.Json);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);

        var existing = Read(connection, template.Id, tx);
        if (existing is not null && JsonSerializer.Serialize(existing.Definition, WorkflowDefinition.Json) == json)
            return existing; // Same save retried after a lost response.
        if ((existing?.Revision ?? 0) != template.Revision)
            throw new WorkflowException("This template changed. Reopen it or save a new copy.", conflict: true);

        var saved = template with { Revision = template.Revision + 1 };
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO workflow_templates (id, definition, revision) VALUES ($id, $definition, $revision)
            ON CONFLICT(id) DO UPDATE SET definition = excluded.definition, revision = excluded.revision;
            """;
        cmd.Parameters.AddWithValue("$id", template.Id.ToString());
        cmd.Parameters.AddWithValue("$definition", json);
        cmd.Parameters.AddWithValue("$revision", saved.Revision);
        cmd.ExecuteNonQuery();
        tx.Commit();
        return saved;
    }

    public void Delete(Guid id, int revision)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM workflow_templates WHERE id = $id AND revision = $revision;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$revision", revision);
        if (cmd.ExecuteNonQuery() != 1)
            throw new WorkflowException("This template changed. Reload the list.", conflict: true);
    }
}
