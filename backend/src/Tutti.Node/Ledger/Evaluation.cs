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
