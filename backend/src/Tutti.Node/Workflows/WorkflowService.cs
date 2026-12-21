using System.Text.Json;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;

namespace Tutti.Node.Workflows;

/// <summary>Starts an owner-requested graph exactly once on this node (L2-090).</summary>
public sealed class WorkflowService(WorkflowStore store, LocalLedger ledger, CurrentFactory factory, TimeProvider time)
{
    private readonly Lock _gate = new();

    public WorkflowRun Start(WorkflowRequest request)
    {
        if (request.Id == Guid.Empty || request.Definition is null)
            throw new WorkflowException("A run ID and a workflow are required.");
        var plan = request.Definition.Plan();
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            if (store.Get(request.Id) is { } existing)
            {
                if (JsonSerializer.Serialize(existing.Definition) != JsonSerializer.Serialize(request.Definition))
                    throw new WorkflowException("This run ID was already used for another workflow.", conflict: true);
                return existing;
            }
            var ids = plan.ToDictionary(p => p.Card.Id, _ => Guid.NewGuid());
            var jobs = plan.Select(p => new WorkflowJob(p.Card.Id, ids[p.Card.Id])).ToArray();
            var run = new WorkflowRun(request.Id, request.Definition, time.GetUtcNow(), jobs);
            var events = plan.Select(p => new JobCreated
            {
                JobId = ids[p.Card.Id],
                Draft = p.Draft with
                {
                    DependsOn = p.Card.After.Select(id => ids[id]).ToArray(),
                    DedupKey = $"workflow:{ids[p.Card.Id]:N}",
                },
            }).ToArray();
            ledger.RecordBatch(events, (connection, tx) =>
            {
                if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
                store.Insert(connection, tx, run);
            });
            return store.Get(run.Id)!;
        }
    }
}
