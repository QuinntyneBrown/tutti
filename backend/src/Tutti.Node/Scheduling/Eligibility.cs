using Tutti.Node.Jobs;

namespace Tutti.Node.Scheduling;

/// <summary>
/// Which nodes can take a job (L2-022), shared by the worker that claims jobs and by the job list that warns
/// about jobs nobody can run. A node is eligible when it accepts work, has a free slot and has every capability
/// the job requires; a job that names a repository also requires <c>tool:git</c>. A usable agent is the
/// <c>agent:&lt;profile&gt;</c> capability, which a node advertises only for installed agents.
/// </summary>
public static class Eligibility
{
    public const string Git = "tool:git";

    /// <summary>What a node must have to run the job: its required capabilities, plus <c>tool:git</c> for a repository.</summary>
    public static IReadOnlyList<string> Required(JobDraft draft) =>
        draft.Repository is null || draft.RequiredCapabilities.Contains(Git)
            ? draft.RequiredCapabilities
            : [.. draft.RequiredCapabilities, Git];

    /// <summary>The required capabilities a node with <paramref name="capabilities"/> lacks, in the job's order.</summary>
    public static IReadOnlyList<string> Missing(JobDraft draft, IEnumerable<string> capabilities)
    {
        var has = capabilities.ToHashSet(StringComparer.Ordinal);
        return Required(draft).Where(c => !has.Contains(c)).ToList();
    }

    /// <summary>Whether a node can take the job now.</summary>
    public static bool CanTake(JobDraft draft, bool accepting, int freeSlots, IEnumerable<string> capabilities) =>
        accepting && freeSlots > 0 && Missing(draft, capabilities).Count == 0;

    /// <summary>
    /// For a job no online node can run, the capabilities missing on the node that comes closest (fewest missing);
    /// null when at least one online node has them all (L2-022 AC2).
    /// </summary>
    public static IReadOnlyList<string>? MissingOnline(JobDraft draft, IEnumerable<IEnumerable<string>> onlineNodes)
    {
        IReadOnlyList<string>? best = null;
        foreach (var node in onlineNodes)
        {
            var missing = Missing(draft, node);
            if (missing.Count == 0) return null;
            if (best is null || missing.Count < best.Count) best = missing;
        }
        return best ?? Required(draft);
    }
}

/// <summary>
/// Marks queued jobs that no online node can run (L2-022 AC2): this node and every online peer are checked with
/// <see cref="Eligibility.MissingOnline"/>. The UI shows the warning once the job has waited 10 s.
/// </summary>
public sealed class UnrunnableJobs(Ledger.LedgerStore store, Settings.NodeCapabilities capabilities, Presence.PeerTable peers)
{
    public Ledger.JobSummary Annotate(Ledger.JobSummary summary)
    {
        if (summary.Status != Ledger.JobStatus.Queued || store.GetJob(summary.JobId) is not { } job) return summary;
        var online = peers.Snapshot().Where(p => p.Status == Presence.PeerStatus.Online).Select(p => (IEnumerable<string>)p.Capabilities)
            .Prepend(capabilities.All);
        return summary with { MissingCapabilities = Eligibility.MissingOnline(job.Draft, online) };
    }
}
