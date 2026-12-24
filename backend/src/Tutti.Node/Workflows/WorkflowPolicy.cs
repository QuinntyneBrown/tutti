using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Tutti.Node.Workspaces;

namespace Tutti.Node.Workflows;

/// <summary>What a run may do by itself while nobody watches (L1-032). Everything is off unless the owner chose it.</summary>
public sealed partial record WorkflowPolicy(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Integrate = false)
{
    /// <summary>The policy of a nested run: its own, else what the outer run allows for reviewed lists.</summary>
    internal static WorkflowPolicy? ForNested(WorkflowPolicy? own, WorkflowPolicy? outer) => own ?? outer;

    internal void Validate(WorkflowDefinition definition)
    {
        if (Integrate && !Lists(definition).Any())
            throw new WorkflowException("Merging accepted changes needs a job that creates a reviewed task list.");
        if (!Integrate) return;
        foreach (var card in Lists(definition))
        {
            if (card.Repository is null || !JobWorkspaces.IsGitHub(card.Repository.Url))
                throw new WorkflowException($"Choose a GitHub repository for job {card.Id} to merge accepted changes.");
            if (card.Repository.Ref is { } name && Revision().IsMatch(name))
                throw new WorkflowException($"Choose a branch instead of a revision for job {card.Id} to merge accepted changes.");
        }
    }

    private static IEnumerable<WorkflowCard> Lists(WorkflowDefinition definition) => definition.Cards.SelectMany(card =>
        card.Workflow is { Unattended: null } nested ? Lists(nested)
        : card.Generation is not null && IssueReview.Enabled(card.Prompt) ? [card] : []);

    [GeneratedRegex("^[0-9a-fA-F]{40}$")]
    private static partial Regex Revision();
}
