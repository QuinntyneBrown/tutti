using Tutti.Node.Ledger;

namespace Tutti.Node.Workflows;

public sealed record StepEvaluation(int CardId, Guid JobId, string Title, string Lifecycle, Evaluation? Evaluation);

internal static class WorkflowEvaluation
{
    internal const string Integration = "Verify the combined workflow results against all requested criteria. Repair remaining gaps and provide evidence.";

    // Resolve once, before assigning job IDs. Keep the saved/editor definition unchanged.
    internal static WorkflowDefinition WithEvaluation(this WorkflowDefinition definition)
    {
        if (definition.Evaluation is not { Length: > 0 } && !definition.Cards.Any(c => c.Workflow is not null))
            return definition;
        var cards = definition.Cards.Select(c => c.Workflow is null ? c : c with { Workflow = c.Workflow.WithEvaluation() }).ToList();
        if (definition.Evaluation is { Length: > 0 } criteria)
        {
            var predecessors = cards.SelectMany(c => c.After).ToHashSet();
            var ends = cards.Where(c => !predecessors.Contains(c.Id)).ToArray();
            var id = Enumerable.Range(1, cards.Count + 1).First(i => cards.All(c => c.Id != i));
            cards.Add(new WorkflowCard(id, Math.Min(16000, ends.Max(c => c.X) + 320), ends[0].Y,
                "Evaluate workflow", Integration, [.. ends.Select(c => c.Id)], Evaluation: criteria));
        }
        return definition with { Cards = [.. cards], Evaluation = null };
    }

    internal static WorkflowRun WithEvidence(this WorkflowRun run, WorkflowStore store, LedgerStore ledger)
    {
        var steps = new List<StepEvaluation>();
        foreach (var (id, card, _) in WorkflowStore.Members(run, store.Get))
        {
            var job = ledger.GetJob(id);
            steps.Add(new(card, id, job?.Draft.Title ?? run.Definition.Cards.FirstOrDefault(c => c.Id == card)?.Title ?? "Step",
                job?.Lifecycle ?? run.Lifecycle, job is null ? null : Evaluation.For(job)));
        }
        return run with { Evaluation = [.. steps] };
    }
}
