using System.Text.Json;
using Tutti.Node.Jobs;

namespace Tutti.Node.Ledger;

// A criterion index is stable across attempts. Index -1 is the execution ticket.
public sealed record Finding([property: System.Text.Json.Serialization.JsonRequired] int Criterion, string Outcome, string Evidence);
public sealed record Evaluation(string[] Criteria, int Iteration, Finding[] Findings, Finding[] Tickets, string Phase, Finding[] Resolved)
{
    public static string[] CriteriaFor(JobDraft draft) =>
        [draft.Prompt, .. draft.Evaluation ?? [], .. draft.Checks?.Select(c => $"Verify {c.Name}") ?? []];

    // Compact snapshots retain the last evidence per ticket. Full iterations remain in the event stream.
    internal static Finding[]? Record(JobState job, JobRequeued attempt)
    {
        if (attempt.Attempt is not { } error) return job.Repairs;
        var gaps = attempt.Findings?.Where(f => f.Outcome == "fix").ToArray();
        if (gaps is not { Length: > 0 }) gaps = [new(-1, "fix", error.Summary ?? error.Cause)];
        return [.. gaps.Concat(job.Repairs ?? []).DistinctBy(f => f.Criterion)];
    }

    /// <summary>From this many evaluations in a row with the same criterion open, evaluator and agent are told (L2-356).</summary>
    public const int Repeats = 3;

    /// <summary>For each open criterion, how many evaluations in a row left it open. Other interruptions don't count.</summary>
    public static IReadOnlyDictionary<int, int> OpenRounds(IEnumerable<LedgerEvent> events)
    {
        var rounds = new Dictionary<int, int>();
        foreach (var finding in events.OfType<JobRequeued>().SelectMany(e => e.Findings ?? []))
            if (finding.Outcome == "fix") rounds[finding.Criterion] = rounds.GetValueOrDefault(finding.Criterion) + 1;
            else rounds.Remove(finding.Criterion);
        return rounds;
    }

    /// <summary>
    /// Whether a job used up its attempts without getting anywhere (L2-359): as many failures in a row as it has attempts.
    /// A gap that an evaluator found in finished work is progress, and starts the count over. A crash says nothing about
    /// the job, unless the next run ends that way too (L2-361).
    /// </summary>
    public static bool Spent(IEnumerable<LedgerEvent> events)
    {
        var (failures, allowed, interrupted) = (0, int.MaxValue, false);
        foreach (var e in events)
            if (e is JobCreated created) allowed = Math.Max(1, created.Draft.MaxAttempts);
            else if (e is JobRequeued { ConsumesAttempt: true } failed)
            {
                var again = interrupted;
                interrupted = failed.Attempt?.Cause == FailureCauses.Interrupted;
                failures = failed is { Reason: "evaluation", Findings: not null } ? 0
                    : interrupted && !again ? failures : failures + 1;
            }
        return failures >= allowed;
    }

    /// <summary>One sentence per criterion that stayed open <see cref="Repeats"/> times or more, or null without any.</summary>
    public static string? RepeatedGaps(IEnumerable<LedgerEvent> events)
    {
        var stuck = OpenRounds(events).Where(r => r.Value >= Repeats).OrderBy(r => r.Key)
            .Select(r => $"Criterion {r.Key} stayed open in {r.Value} evaluations in a row.").ToArray();
        return stuck.Length == 0 ? null : string.Join(" ", stuck);
    }

    public static Evaluation For(JobState job, string? stage = null)
    {
        var criteria = CriteriaFor(job.Draft);
        var findings = job.Status == JobStatus.Cancelled
            ? criteria.Select((_, i) => new Finding(i, "withdrawn", job.Reason ?? "Cancelled")).ToArray()
            : job.Findings ?? [];
        var tickets = findings.Where(f => f.Outcome == "fix").ToList();
        if (!job.Status.IsTerminal() && job.LastAttempt is { } last && (tickets.Count == 0 || last.Cause != "evaluation"))
            tickets.Add(new(-1, "fix", last.Summary ?? last.Cause));
        var phase = job.Status switch
        {
            JobStatus.Cancelled => "Withdrawn",
            JobStatus.Failed => "Historical error",
            JobStatus.Succeeded when findings.Length == 0 => "Historical result",
            JobStatus.Succeeded when findings.Any(f => f.Outcome == "descope") => "Verified with descopes",
            JobStatus.Succeeded => "Verified",
            _ when stage == "Evaluating" => stage,
            _ when tickets.Count > 0 => "Repair",
            JobStatus.Blocked => "Waiting for prerequisites",
            JobStatus.Queued => "Waiting for a worker",
            _ => stage ?? "Executing"
        };
        return new(criteria, job.AttemptCount + 1, findings, [.. tickets], phase,
            job.Status == JobStatus.Succeeded ? job.Repairs ?? [] : []);
    }

    public static Finding[] Read(string json, JobState job)
    {
        var criteria = CriteriaFor(job.Draft);
        var rows = JsonSerializer.Deserialize<Finding[]>(json, JsonSerializerOptions.Web);
        if (rows is null || rows.Length != criteria.Length ||
            rows.Any(r => r is null || string.IsNullOrWhiteSpace(r.Evidence) || r.Outcome is not ("pass" or "fix" or "descope")) ||
            !rows.Select(r => r.Criterion).Order().SequenceEqual(Enumerable.Range(0, criteria.Length)))
            throw new InvalidDataException("Provide one evidenced decision per criterion.");
        Array.Sort(rows, (a,b) => a.Criterion.CompareTo(b.Criterion));
        foreach (var old in job.Findings ?? [])
            if (old.Outcome == "descope") rows[old.Criterion] = old;
        return rows;
    }
}
