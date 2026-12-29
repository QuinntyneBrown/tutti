using Tutti.Node.Ledger;

namespace Tutti.Node.Jobs;

/// <summary>
/// The answer to a submission: the job that will run and whether it already existed (L2-020, L2-021), or, when the
/// draft's dependencies are refused (L2-032), an error <see cref="Code"/> and <see cref="Message"/> for <c>dependsOn</c>.
/// </summary>
public sealed record SubmitResult(Guid JobId, JobStatus Status, bool Deduplicated, string? Code = null, string? Message = null, bool Replayed = false)
{
    public bool Refused => Code is not null;

    public static SubmitResult Refuse(string code, string message) => new(Guid.Empty, default, false, code, message);
}

/// <summary>Turns a validated draft into a durable <c>JobCreated</c> event (L2-020).</summary>
public sealed class JobSubmission(LocalLedger ledger, LedgerStore store, IdempotencyKeys keys, Callbacks.CallbackSecrets callbacks,
    Workflows.WorkflowChaining chaining)
{
    public const string UnknownDependency = "unknown-dependency";
    public const string DependencyCycle = "dependency-cycle";
    public const string IdempotencyKeyReused = "idempotency-key-reused";

    private readonly Lock _gate = new();

    /// <param name="client">The client program that sent the draft (L2-062), or null for the UI.</param>
    /// <param name="idempotency">The client's Idempotency-Key and body hash (L2-068), checked under the same lock, so requests sent at once make one job.</param>
    /// <param name="callback">Where to post when the job ends (L2-073); its secret is kept here, never in the ledger.</param>
    public SubmitResult Submit(JobDraft draft, Guid? retryOf = null, JobClient? client = null, IdempotencyRequest? idempotency = null,
        CallbackRequest? callback = null)
    {
        lock (_gate)
        {
            // L2-068: a live key returns its job, whatever its status; with another body it is refused.
            if (idempotency is not null && keys.Find(idempotency.ClientId, idempotency.Key) is { } record)
            {
                if (record.BodyHash != idempotency.BodyHash)
                    return SubmitResult.Refuse(IdempotencyKeyReused, $"The key {idempotency.Key} was used for another request.");
                if (store.GetJob(record.JobId) is not null)
                {
                    ledger.Record(new JobKeyReceived { JobId = record.JobId, Key = idempotency.Key });
                    return new SubmitResult(record.JobId, store.GetJob(record.JobId)!.Status, Deduplicated: true, Replayed: true);
                }
            }

            var result = SubmitDraft(draft, retryOf, client, idempotency?.Key, callback);
            if (idempotency is not null && !result.Refused) keys.Remember(idempotency.ClientId, idempotency.Key, idempotency.BodyHash, result.JobId);
            return result;
        }
    }

    private SubmitResult SubmitDraft(JobDraft draft, Guid? retryOf, JobClient? client, string? key, CallbackRequest? callback)
    {
        // L2-032 AC3: every dependency must already exist. L2-062 AC5: for a client, only its own jobs exist.
        foreach (var dependency in draft.DependsOn)
            if (store.GetJob(dependency) is not { } needed || (client is not null && needed.Client?.Id != client.Id)
                || (needed.Draft.LocalOnly && !draft.LocalOnly))
                return SubmitResult.Refuse(UnknownDependency, $"There is no job {dependency}.");

        if (chaining.ValidateJobWaits(draft, client) is { } refusedWorkflow)
            return refusedWorkflow;

        // L2-021: an active job with the same identity is returned instead of a second run; a client's identity names it.
        if (store.FindActiveDuplicate(DedupIdentity.Of(draft, client?.Id)) is { } existing)
        {
            // L2-032 AC4, L2-325 AC6: the draft names that job, so waiting on it (directly or through workflows/jobs) would be a cycle.
            if (chaining.ReachesJob(draft.DependsOn, draft.DependsOnWorkflows, existing.JobId))
                return SubmitResult.Refuse(DependencyCycle, $"Job {existing.JobId} would wait on itself.");
            return new SubmitResult(existing.JobId, existing.Status, Deduplicated: true);
        }

        var id = Guid.NewGuid();
        // The secret is stored before the job exists, so the callback can be signed however soon the job ends.
        if (callback is not null) callbacks.Remember(id, callback.Secret);
        var createdEvent = new JobCreated
        {
            JobId = id, Draft = draft, RetryOf = retryOf, Client = client, IdempotencyKey = key, CallbackUrl = callback?.Url,
        };
        LedgerEvent created;
        if (draft.DependsOnWorkflows is { Count: > 0 } wfIds)
        {
            if (chaining.TryImmediateJobResults(wfIds) is { } immediate)
            {
                created = ledger.RecordBatch([createdEvent, new JobWorkflowDependenciesMet { JobId = id, Workflows = immediate }], null)[0];
            }
            else
            {
                created = ledger.RecordBatch([createdEvent], (conn, tx) => Workflows.WorkflowChaining.SaveJobWaits(conn, tx, id, wfIds))[0];
                chaining.Wake();
            }
        }
        else
        {
            created = ledger.Record(createdEvent);
        }
        var status = store.GetJob(created.JobId)?.Status
            ?? (draft.DependsOn.Count > 0 || draft.DependsOnWorkflows is { Count: > 0 } ? JobStatus.Blocked : JobStatus.Queued);
        return new SubmitResult(created.JobId, status, Deduplicated: false);
    }
}
