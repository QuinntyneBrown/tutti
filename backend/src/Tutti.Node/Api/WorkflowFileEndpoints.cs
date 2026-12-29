using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Tutti.Node.Jobs;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

/// <summary>L2-098. An owner can exchange definitions without saving or executing them.</summary>
internal static class WorkflowFileEndpoints
{
    private sealed record WorkflowFile(string Format, int Version, WorkflowDefinition Definition);
    private const string Format = "tutti.workflow";
    private const int Version = 1;
    internal static readonly JsonSerializerOptions FileJson = new(WorkflowDefinition.Json)
    {
        AllowDuplicateProperties = false,
        PropertyNameCaseInsensitive = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Only for the JSON attachment. Preserve readable prompt text in source control.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };
    internal static readonly JsonSerializerOptions CompactJson = new(FileJson) { WriteIndented = false };

    internal static void MapWorkflowFiles(this RouteGroupBuilder workflows)
    {
        var files = workflows.MapGroup("");
        files.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        files.MapGet("/templates/{id:guid}/download", (Guid id, WorkflowTemplates templates) =>
            templates.Get(id) is { } item ? Download(item.Definition) : Results.NotFound());
        files.MapGet("/{id:guid}/download", (Guid id, WorkflowStore runs) =>
            runs.OriginalDefinition(id) is { } original
                ? Download(original.ReuseTitles ? original.Definition : WithPromptTitles(original.Definition))
                : Results.NotFound());
        files.MapPost("/download", Read<WorkflowDefinition>(Download));
        files.MapPost("/upload", Read<WorkflowFile>(file => Results.Ok(DefinitionOf(file))));

        static Func<HttpContext, Task<IResult>> Read<T>(Func<T, IResult> action) =>
            http => WorkflowEndpoints.Read(http, action, FileJson);
    }

    internal static WorkflowDefinition ReadBundle(Stream stream) =>
        DefinitionOf(JsonSerializer.Deserialize<WorkflowFile>(stream, FileJson)
            ?? throw new WorkflowException("Missing bundled workflow."));

    private static WorkflowDefinition DefinitionOf(WorkflowFile file)
    {
        if (file.Format != Format || file.Version != Version)
            throw new WorkflowException("Choose a version 1 Tutti workflow file.");
        Validate(file.Definition);
        return file.Definition;
    }

    private static void Validate(WorkflowDefinition definition)
    {
        if (definition is null) throw new WorkflowException("The workflow definition is missing.");
        definition.Plan();
        WorkflowParameters.Validate(definition);
    }

    // Automatic titles can reveal launch values even when the prompts have placeholders.
    // Without an identical saved template, name the export using only unexpanded text.
    private static WorkflowDefinition WithPromptTitles(WorkflowDefinition source)
    {
        static string Excerpt(string prompt)
        {
            var line = prompt.AsSpan().Trim();
            var end = line.IndexOfAny('\r', '\n');
            if (end >= 0) line = line[..end].TrimEnd();
            if (line.Length <= 96) return line.ToString();
            var length = char.IsHighSurrogate(line[94]) ? 94 : 95;
            return line[..length].ToString() + "…";
        }

        return source with
        {
            Title = source.Cards.FirstOrDefault(c => c.Kind is not ("pause" or "workflow")) is { } first
                ? Excerpt(first.Prompt)
                : source.Cards.FirstOrDefault(c => c.Kind == "workflow")?.Title ?? "Workflow with a pause",
            Cards = source.Cards.Select(c => c.Kind switch
            {
                "pause" => c with { Title = $"Pause {c.Id}" },
                "workflow" => c with { Workflow = c.Workflow is null ? null : WithPromptTitles(c.Workflow) },
                _ => c with { Title = $"Job {c.Id} · {Excerpt(c.Prompt)}" },
            }).ToArray(),
        };
    }

    private static IResult Download(WorkflowDefinition definition)
    {
        Validate(definition);
        definition = WorkflowSignIns.Mark(definition, null);
        return Attachment(new WorkflowFile(Format, Version, definition), definition.Title, "workflow");
    }

    internal static IResult Attachment<T>(T file, string title, string suffix)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(file, FileJson);
        if (bytes.Length > WorkflowEndpoints.BodyLimit)
        {
            bytes = JsonSerializer.SerializeToUtf8Bytes(file, CompactJson);
            if (bytes.Length > WorkflowEndpoints.BodyLimit)
                return Results.Problem(statusCode: 413, title: $"Keep the {suffix} file within 1 MiB.");
        }
        var stem = Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        var name = $"{stem}.{suffix}.json";
        return Results.File(bytes, "application/json", ArtifactInfo.IsSafeName(name) ? name : $"tutti.{suffix}.json");
    }
}
