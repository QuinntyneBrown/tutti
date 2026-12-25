using System.Text.Json;

namespace Tutti.Node.Workflows;

/// <summary>
/// Ties a run to the saved workflow it came from (L2-289 AC3). Only Tutti writes the mark, after it compared the
/// steps with the saved ones; one that comes in with a request or a file is taken out.
/// </summary>
internal static class WorkflowSignIns
{
    public static bool Asks(WorkflowDefinition definition) =>
        definition.Cards.Any(c => c.Access?.SignIns is { Length: > 0 } || c.Workflow is { } inner && Asks(inner));

    /// <summary>The same definition with this mark on every step that has access, or without one.</summary>
    public static WorkflowDefinition Mark(WorkflowDefinition definition, Guid? workflow)
    {
        if (definition?.Cards is null || !definition.Cards.Any(c => c is { Access: not null } or { Workflow: not null })) return definition!;
        return definition with
        {
            Cards = [.. definition.Cards.Select(c => c is null ? c! : c with
            {
                Access = c.Access is { } access ? access with { Workflow = access.SignIns is { Length: > 0 } ? workflow : null } : null,
                Workflow = c.Workflow is { } inner ? Mark(inner, workflow) : null,
            })],
        };
    }

    /// <summary>The same request sent again: everything is equal but the mark, which only Tutti writes.</summary>
    public static bool Identical(WorkflowDefinition a, WorkflowDefinition b) =>
        JsonSerializer.Serialize(Mark(a, null), WorkflowDefinition.Json) == JsonSerializer.Serialize(Mark(b, null), WorkflowDefinition.Json);

    /// <summary>Whether a run does what the saved workflow does.</summary>
    public static bool Same(WorkflowDefinition a, WorkflowDefinition b) => Text(a) == Text(b);

    // Where a step is on the canvas doesn't change what it does. Tutti can make up titles and kinds again for each run.
    private static string Text(WorkflowDefinition definition) => JsonSerializer.Serialize(Flat(Mark(definition, null)), WorkflowDefinition.Json);

    private static WorkflowDefinition Flat(WorkflowDefinition definition) => definition with
    {
        Title = "",
        Cards = [.. definition.Cards.Select(c => c with { X = 0, Y = 0, Title = "", Kind = c.Kind is "pause" or "workflow" ? c.Kind : "", Workflow = c.Workflow is { } inner ? Flat(inner) : null })],
    };
}
