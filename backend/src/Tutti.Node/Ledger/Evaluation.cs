using System.Text.Json;
using Tutti.Node.Jobs;

namespace Tutti.Node.Ledger;

// A criterion index is stable across attempts. Index -1 is the execution ticket.
public sealed record Finding([property: System.Text.Json.Serialization.JsonRequired] int Criterion, string Outcome, string Evidence);
public sealed record Evaluation(string[] Criteria, int Iteration, Finding[] Findings, Finding[] Tickets)
{
    public static string[] CriteriaFor(JobDraft draft) =>
        [draft.Prompt, .. draft.Evaluation ?? [], .. draft.Checks?.Select(c => $"Verify {c.Name}") ?? []];

    public static Evaluation For(JobState job)
    {
        var criteria = CriteriaFor(job.Draft);
        var findings = job.Status == JobStatus.Cancelled
            ? criteria.Select((_, i) => new Finding(i, "withdrawn", job.Reason ?? "Cancelled")).ToArray()
            : job.Findings ?? [];
        var tickets = findings.Where(f => f.Outcome == "fix").ToList();
        if (!job.Status.IsTerminal() && job.LastAttempt is { } last && (tickets.Count == 0 || last.Cause != "evaluation"))
            tickets.Add(new(-1, "fix", last.Summary ?? last.Cause));
        return new(criteria, job.AttemptCount + 1, findings, [.. tickets]);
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
