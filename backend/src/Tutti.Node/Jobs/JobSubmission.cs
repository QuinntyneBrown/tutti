using Tutti.Node.Ledger;

namespace Tutti.Node.Jobs;

/// <summary>
/// The answer to a submission: the job that will run and whether it already existed (L2-020, L2-021), or, when the
/// draft's dependencies are refused (L2-032), an error <see cref="Code"/> and <see cref="Message"/> for <c>dependsOn</c>.
/// </summary>
public sealed record SubmitResult(Guid JobId, JobStatus Status, bool Deduplicated, string? Code = null, string? Message = null)
{
    public bool Refused => Code is not null;

    public static SubmitResult Refuse(string code, string message) => new(Guid.Empty, default, false, code, message);
}

/// <summary>Turns a validated draft into a durable <c>JobCreated</c> event (L2-020).</summary>
public sealed class JobSubmission(LocalLedger ledger, LedgerStore store)
{
    public const string UnknownDependency = "unknown-dependency";
    public const string DependencyCycle = "dependency-cycle";

    private readonly Lock _gate = new();

    /// <param name="client">The client program that sent the draft (L2-062), or null for the UI.</param>
    public SubmitResult Submit(JobDraft draft, Guid? retryOf = null, JobClient? client = null)
    {
        lock (_gate)
        {
            // L2-032 AC3: every dependency must already exist. L2-062 AC5: for a client, only its own jobs exist.
            foreach (var dependency in draft.DependsOn)
                if (store.GetJob(dependency) is not { } needed || (client is not null && needed.Client?.Id != client.Id))
                    return SubmitResult.Refuse(UnknownDependency, $"There is no job {dependency}.");

            // L2-021: an active job with the same identity is returned instead of a second run; a client's identity names it.
            if (store.FindActiveDuplicate(DedupIdentity.Of(draft, client?.Id)) is { } existing)
            {
                // L2-032 AC4: the draft names that job, so waiting on it (directly or through others) would be a cycle.
                if (Reaches(draft.DependsOn, existing.JobId))
                    return SubmitResult.Refuse(DependencyCycle, $"Job {existing.JobId} would wait on itself.");
                return new SubmitResult(existing.JobId, existing.Status, Deduplicated: true);
            }

            var created = ledger.Record(new JobCreated { JobId = Guid.NewGuid(), Draft = draft, RetryOf = retryOf, Client = client });
            var status = store.GetJob(created.JobId)?.Status ?? (draft.DependsOn.Count > 0 ? JobStatus.Blocked : JobStatus.Queued);
            return new SubmitResult(created.JobId, status, Deduplicated: false);
        }
    }

    /// <summary>Whether <paramref name="target"/> is one of the jobs or among what they wait on, transitively.</summary>
    private bool Reaches(IEnumerable<Guid> from, Guid target)
    {
        var seen = new HashSet<Guid>();
        var work = new Stack<Guid>(from);
        while (work.TryPop(out var id))
        {
            if (id == target) return true;
            if (!seen.Add(id) || store.GetJob(id) is not { } job) continue;
            foreach (var next in job.Draft.DependsOn) work.Push(next);
        }
        return false;
    }
}
