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
    public const string Publish = "git:publish";

    /// <summary>What a node must have to run the job: its required capabilities, plus <c>tool:git</c> for a repository and tier capabilities for <c>modelTier</c> (L2-312).</summary>
    public static IReadOnlyList<string> Required(JobDraft draft)
    {
        var needGit = draft.Repository is not null && !draft.RequiredCapabilities.Contains(Git);
        if (!needGit && draft.ModelTier is null) return draft.RequiredCapabilities;

        var list = new List<string>(draft.RequiredCapabilities);
        if (needGit) list.Add(Git);
        if (draft.ModelTier is { } tier)
        {
            var namedAgents = draft.RequiredCapabilities
                .Where(c => c.StartsWith("agent:", StringComparison.Ordinal) && !c.Contains(":tier:", StringComparison.Ordinal))
                .Select(c => c["agent:".Length..])
                .ToList();
            if (namedAgents.Count > 0)
            {
                foreach (var name in namedAgents)
                {
                    var cap = $"agent:{name}:tier:{tier}";
                    if (!list.Contains(cap)) list.Add(cap);
                }
            }
            else
            {
                var cap = $"tier:{tier}";
                if (!list.Contains(cap)) list.Add(cap);
            }
        }
        return list;
    }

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

/// <summary>Why no computer has taken a queued job yet (L2-069), in plain words; <see cref="Capabilities"/> for <c>missing-capabilities</c>;
/// <see cref="Agent"/> and, when known, <see cref="Until"/> for <c>agent-limit</c> and <c>agent-signed-out</c> (L2-271).</summary>
public sealed record JobWaiting(string Reason, string Message, IReadOnlyList<string>? Capabilities = null,
    string? Agent = null, DateTimeOffset? Until = null)
{
    public const string NoComputerAccepting = "no-computer-accepting";
    public const string NoOtherComputer = "no-other-computer";
    public const string MissingCapabilities = "missing-capabilities";
    public const string NoAgent = "no-agent";
    public const string AgentLimit = "agent-limit";
    public const string AgentSignedOut = "agent-signed-out";
    public const string AllBusy = "all-busy";
    public const string RunLimit = "run-limit";

    internal static readonly JobWaiting Held = new(RunLimit, "Its workflow run reached a limit. Raise the limit on the run's page to go on.");
}

/// <summary>One computer as the waiting check sees it: this one, or an online peer as its last Announce described it.</summary>
public sealed record Candidate(bool Accepting, int FreeSlots, IReadOnlyList<string> Capabilities, bool Updating = false);

public static class Waiting
{
    private const string Lead = "No computer can take this job.";

    /// <summary>
    /// The first reason, in L2-069's order, that none of <paramref name="computers"/> can take the job now, or null when one can.
    /// Each step keeps only the computers that passed the ones before, so the reason given is the one that stops the last of them.
    /// </summary>
    /// <param name="factory">The factory's name, for "joins Studio"; null on a computer that is on its own.</param>
    public static JobWaiting? For(JobDraft draft, IReadOnlyList<Candidate> computers, string? factory)
    {
        if (draft.TargetComputer is { } target && computers.Count == 0)
            return new("target-offline", $"Waiting for {target.Name} to come online.");
        if (draft.ExternalOnly && computers.Count == 0)
        {
            var until = factory is null ? "another computer is online" : $"another computer joins {factory}";
            return new(JobWaiting.NoOtherComputer, $"No other computer is online to take this job. It stays queued until {until}, or you cancel it.");
        }
        var accepting = computers.Where(c => c.Accepting).ToList();
        if (accepting.Count == 0)
            return draft.ExternalOnly
                ? new(JobWaiting.NoComputerAccepting, "No other computer is accepting jobs. It stays queued until another computer turns on Accept jobs, or you cancel it.")
                : new(JobWaiting.NoComputerAccepting, $"{Lead} None is accepting jobs. It stays queued until an owner turns on Accept jobs, or you cancel it.");


        if (Suspended(draft, accepting) is { } suspended) return suspended;
        if (Eligibility.MissingOnline(draft, accepting.Select(c => (IEnumerable<string>)c.Capabilities)) is { Count: > 0 } missing)
        {
            var names = List(missing);
            if (draft.LocalOnly)
                return new(JobWaiting.MissingCapabilities, $"This computer needs {names} to run the job.", missing);
            if (draft.ExternalOnly)
            {
                var otherUntil = factory is null ? $"another computer with {names} is online" : $"another computer with {names} joins {factory}";
                return new(JobWaiting.MissingCapabilities, $"No other computer has {names}. It stays queued until {otherUntil}, or you cancel it.", missing);
            }
            var until = factory is null ? $"a computer with {names} is online" : $"a computer with {names} joins {factory}";
            return new(JobWaiting.MissingCapabilities, $"{Lead} None has {names}. It stays queued until {until}, or you cancel it.", missing);
        }

        var capable = accepting.Where(c => Eligibility.Missing(draft, c.Capabilities).Count == 0).ToList();
        var withAgent = capable.Where(c => c.Capabilities.Any(x => x.StartsWith("agent:", StringComparison.Ordinal))).ToList();
        if (withAgent.Count == 0)
            return draft.ExternalOnly
                ? new(JobWaiting.NoAgent, "No other computer has a working agent. It stays queued until one does, or you cancel it.")
                : new(JobWaiting.NoAgent, $"{Lead} None has a working agent. It stays queued until one does, or you cancel it.");

        if (withAgent.All(c => c.FreeSlots <= 0))
            return withAgent.Any(c => c.Updating)
                ? new("update-waiting", "This computer is updating. Work resumes after the restart.")
                : draft.ExternalOnly
                    ? new(JobWaiting.AllBusy, "Every other computer that can run this job is busy. It starts when one is free.")
                    : new(JobWaiting.AllBusy, "Every computer that can run this job is busy. It starts when one is free.");
        return null;
    }

    /// <summary>
    /// L2-271: the job could run on one of the computers if its agent were not suspended. The one that is back first is named.
    /// Null when a computer with a working agent can take the job now.
    /// </summary>
    private static JobWaiting? Suspended(JobDraft draft, IReadOnlyList<Candidate> computers)
    {
        (string Name, bool Limit, long Until)? first = null;
        foreach (var computer in computers)
        {
            var missing = Eligibility.Missing(draft, computer.Capabilities);
            if (missing.Count == 0 && computer.Capabilities.Any(x => x.StartsWith("agent:", StringComparison.Ordinal))) return null;
            foreach (var entry in computer.Capabilities.Where(c => c.StartsWith(Agents.AgentRegistry.SuspendedPrefix, StringComparison.Ordinal)))
            {
                if (entry[Agents.AgentRegistry.SuspendedPrefix.Length..].Split(':') is not [var name, var reason, var until]
                    || !long.TryParse(until, out var at)) continue;
                // Publication and tier capabilities come with the agents that support them, so they are missing while suspended.
                if (missing.Any(m => m != $"agent:{name}" && m != Eligibility.Publish
                    && (draft.ModelTier is null || (m != $"tier:{draft.ModelTier}" && m != $"agent:{name}:tier:{draft.ModelTier}")))) continue;
                var limit = reason == "usage-limit";
                if (first is null || (limit ? at : long.MaxValue) < (first.Value.Limit ? first.Value.Until : long.MaxValue)) first = (name, limit, at);
            }
        }
        return first switch
        {
            null => null,
            { Limit: true } f => new(JobWaiting.AgentLimit, $"{f.Name} is at its usage limit. The job starts after the limit resets.", null, f.Name,
                DateTimeOffset.FromUnixTimeSeconds(f.Until)),
            { } f => new(JobWaiting.AgentSignedOut, $"{f.Name} is signed out. The job starts after you sign in to it again.", null, f.Name),
        };
    }

    /// <summary>"a", "a and b", "a, b and c".</summary>
    private static string List(IReadOnlyList<string> capabilities)
    {
        var items = capabilities.Select(Settings.JobAccess.Describe).ToArray();
        return items.Length == 1 ? items[0] : $"{string.Join(", ", items.Take(items.Length - 1))} and {items[^1]}";
    }
}

/// <summary>
/// Marks queued jobs no computer can take: which capabilities no online node has (L2-022 AC2), and why nobody has
/// taken it (L2-069), over this node and every online peer as their last Announce described them.
/// </summary>
public sealed class UnrunnableJobs(Ledger.LedgerStore store, Settings.NodeCapabilities capabilities, Presence.PeerTable peers,
    Settings.NodeSettingsStore settings, Worker.JobWorker worker, Factory.CurrentFactory factory, Agents.AgentRegistry agents, Updates.UpdateWatch updates,
    Storage.CurrentNode current)
{
    public Ledger.JobSummary Annotate(Ledger.JobSummary summary)
    {
        if (summary.Status != Ledger.JobStatus.Queued || store.GetJob(summary.JobId) is not { } job) return summary;
        var computers = Computers(job);
        return summary with
        {
            MissingCapabilities = Eligibility.MissingOnline(job.Draft, computers.Select(c => (IEnumerable<string>)c.Capabilities)),
            Waiting = job.OnHold ? JobWaiting.Held : Waiting.For(job.Draft, computers, factory.Membership?.Name),
        };
    }

    /// <summary>Why nobody has taken the job yet (L2-069); null unless it is Queued.</summary>
    public JobWaiting? WaitingFor(Ledger.JobState? job) =>
        job is { Status: Ledger.JobStatus.Queued } ? job.OnHold ? JobWaiting.Held : Waiting.For(job.Draft, Computers(job), factory.Membership?.Name) : null;

    private List<Candidate> Computers(Ledger.JobState job)
    {
        var here = settings.Current;
        var myId = current.Identity?.NodeId;
        var computers = new List<Candidate>();
        var target = job.Draft.TargetComputer?.NodeId;
        if ((target is null || target == myId) && !(job.Draft.ExternalOnly && myId is { } id && job.CreatedBy == id))
            computers.Add(new(here.Accepting, worker.FreeSlots, [.. capabilities.All, .. agents.Suspensions], updates.Waiting is { RetryAt: null }));
        if (job.Draft.LocalOnly) return computers;
        computers.AddRange(peers.Snapshot()
            .Where(p => p.Status == Presence.PeerStatus.Online && (target is null || p.NodeId == target) && !(job.Draft.ExternalOnly && p.NodeId == job.CreatedBy))
            .Select(p => new Candidate(p.Accepting, p.FreeSlots, p.Capabilities)));
        return computers;
    }
}
