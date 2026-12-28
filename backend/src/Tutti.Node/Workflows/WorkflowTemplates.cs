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
        var revision = TemplateTable.Save(database, factory, "workflow_templates", template.Id, template.Definition, template.Revision, WorkflowDefinition.Json);
        return template with { Revision = revision };
    }

    public void Delete(Guid id, int revision) => TemplateTable.Delete(database, "workflow_templates", id, revision);
}
