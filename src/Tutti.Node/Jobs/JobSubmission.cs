using Tutti.Node.Ledger;

namespace Tutti.Node.Jobs;

/// <summary>The answer to a submission: the job that will run and whether it already existed (L2-020, L2-021).</summary>
public sealed record SubmitResult(Guid JobId, JobStatus Status, bool Deduplicated);

/// <summary>Turns a validated draft into a durable <c>JobCreated</c> event (L2-020).</summary>
public sealed class JobSubmission(LocalLedger ledger, LedgerStore store)
{
    private readonly Lock _gate = new();

    public SubmitResult Submit(JobDraft draft, Guid? retryOf = null)
    {
        lock (_gate)
        {
            // L2-021: an active job with the same identity is returned instead of a second run.
            if (store.FindActiveDuplicate(DedupIdentity.Of(draft)) is { } existing)
                return new SubmitResult(existing.JobId, existing.Status, Deduplicated: true);

            var created = ledger.Record(new JobCreated { JobId = Guid.NewGuid(), Draft = draft, RetryOf = retryOf });
            var status = draft.DependsOn.Count > 0 ? JobStatus.Blocked : JobStatus.Queued;
            return new SubmitResult(created.JobId, status, Deduplicated: false);
        }
    }
}
