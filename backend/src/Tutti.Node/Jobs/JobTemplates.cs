using System.Text.Json;
using System.Text.Json.Serialization;
using Tutti.Node.Factory;
using Tutti.Node.Storage;
using Tutti.Node.Workflows;

namespace Tutti.Node.Jobs;

public sealed record JobTemplateDefinition(
    string Title,
    string Prompt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JobRepository? Repository = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? RequiredCapabilities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Priority = null,
    int MaxAttempts = 3,
    bool PushBranch = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool LocalOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ExternalOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelTier = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowParameter[]? Parameters = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ComputerTarget? TargetComputer = null)
{
    public JobDraft Validate()
    {
        var draft = ParseDraft(Prompt);
        WorkflowParameters.ValidateJob(Prompt, Parameters);
        return draft;
    }

    public JobDraft Resolve(WorkflowParameterValue[]? values)
    {
        Validate();
        var resolvedPrompt = WorkflowParameters.ResolveJob(Prompt, Parameters, values);
        return ParseDraft(resolvedPrompt);
    }

    private JobDraft ParseDraft(string prompt)
    {
        var body = JsonSerializer.SerializeToElement(new
        {
            title = Title,
            prompt,
            repository = Repository,
            requiredCapabilities = RequiredCapabilities,
            priority = Priority,
            maxAttempts = MaxAttempts,
            pushBranch = PushBranch,
            localOnly = LocalOnly,
            externalOnly = ExternalOnly,
            targetComputer = TargetComputer,
            modelTier = ModelTier,
        }, WorkflowDefinition.Json);
        var parsed = JobDraftParser.Parse(body);
        if (!parsed.IsValid)
        {
            var error = parsed.Errors.First();
            throw new WorkflowException($"{error.Key} — {error.Value[0]}");
        }
        var draft = parsed.Draft!;
        if (draft.RequiredCapabilities.Contains(Scheduling.Eligibility.Publish) && draft.Repository is null)
            throw new WorkflowException("Git publication requires a repository.");
        if (draft.RequiredCapabilities.Any(c => c.StartsWith(Settings.JobAccess.SignIn, StringComparison.Ordinal)))
            throw new WorkflowException("Only a step of a saved workflow can use a sign-in.");
        return draft;
    }
}

public sealed record JobTemplate(Guid Id, JobTemplateDefinition Definition, int Revision);

public sealed record JobTemplateSummary(
    Guid Id,
    string Title,
    int ParameterCount,
    int Revision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelTier = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool LocalOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ExternalOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ComputerTarget? TargetComputer = null);

public sealed record TemplatedJobRequest(
    JobTemplateDefinition Definition,
    WorkflowParameterValue[]? Values = null,
    Guid? TemplateId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid[]? DependsOn = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid[]? DependsOnWorkflows = null);

/// <summary>Local job template definitions only. Template changes never record a ledger event (L2-314).</summary>
public sealed class JobTemplates(NodeDatabase database, CurrentFactory factory)
{
    private const string Table = "job_templates";

    public IReadOnlyList<JobTemplateSummary> List()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT id, json_extract(definition, '$.title'),
                COALESCE(json_array_length(definition, '$.parameters'), 0),
                revision,
                json_extract(definition, '$.modelTier'),
                COALESCE(json_extract(definition, '$.localOnly'), 0),
                COALESCE(json_extract(definition, '$.externalOnly'), 0), json_extract(definition, '$.targetComputer')
            FROM {Table} ORDER BY 2 COLLATE NOCASE, id;
            """;
        using var reader = cmd.ExecuteReader();
        var items = new List<JobTemplateSummary>();
        while (reader.Read())
            items.Add(new(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetBoolean(5),
                reader.GetBoolean(6),
                reader.IsDBNull(7) ? null : JsonSerializer.Deserialize<ComputerTarget>(reader.GetString(7), WorkflowDefinition.Json)));
        return items;
    }

    public JobTemplate? Get(Guid id)
    {
        using var connection = database.Open();
        return TemplateTable.Read<JobTemplateDefinition>(connection, Table, id, WorkflowDefinition.Json) is { } found
            ? new(id, found.Definition, found.Revision) : null;
    }

    public JobTemplate Save(JobTemplate template)
    {
        if (template.Id == Guid.Empty || template.Definition is null || template.Revision < 0)
            throw new WorkflowException("Check the template ID, definition and revision.");
        template.Definition.Validate();
        var revision = TemplateTable.Save(database, factory, Table, template.Id, template.Definition, template.Revision, WorkflowDefinition.Json);
        return template with { Revision = revision };
    }

    public void Delete(Guid id, int revision) => TemplateTable.Delete(database, Table, id, revision);
}
