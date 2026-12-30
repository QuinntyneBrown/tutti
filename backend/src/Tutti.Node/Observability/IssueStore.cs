using System.Text.RegularExpressions;
using Tutti.Node.Ledger;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Observability;

// L2-334. Only the executing node files a report, even when peers replay the ledger.
public sealed partial class IssueStore(IAppDataPaths paths, IConfiguration configuration, LedgerStore ledger,
    CurrentNode current, Redactor redactor, ILogger<IssueStore> logger) : IHostedService
{
    private readonly string _directory = configuration["Tutti:Issues:Directory"] ?? Path.Combine(paths.DataDirectory, "issues");
    private readonly Lock _writer = new();

    public Task StartAsync(CancellationToken token)
    {
        ledger.JobChanged += FileFailure;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken token)
    {
        ledger.JobChanged -= FileFailure;
        return Task.CompletedTask;
    }

    private void FileFailure(JobState job)
    {
        if (job.Status != JobStatus.Failed || job.Node is not Guid worker || worker != current.Identity?.NodeId) return;
        try
        {
            var summary = redactor.Redact(job.Result?.Summary ?? "No summary");
            var details = $"""
                Job: {job.JobId}
                Worker: {worker}
                Completed: {job.CompletedAt:O}
                Attempts: {job.AttemptCount}
                Cause: {FailureCauses.Of(job)}
                Exit code: {job.Result?.ExitCode?.ToString() ?? "unknown"}

                {summary[..Math.Min(summary.Length, 4096)]}
                """;
            Create($"Investigate failed job {job.JobId}", details, job.JobId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not file issue for failed job {JobId}", job.JobId);
        }
    }

    [GeneratedRegex(@"^[0-9]{3,}-(?:job-[a-f0-9]{32}|owner-report)\.md\z")]
    private static partial Regex ReportName();

    public string[] List() => Directory.Exists(_directory)
        ? Directory.EnumerateFiles(_directory, "*.md").Select(path => Path.GetFileName(path))
            .Where(name => ReportName().IsMatch(name)).OrderDescending().ToArray()
        : [];

    // A report can observe the committed failure before JobChanged has finished.
    // Create serializes writers and reuses the filename for the same failed job.
    internal int? LocalFailureNumber(JobState job)
    {
        if (Number(job.JobId) is int number) return number;
        FileFailure(job);
        return Number(job.JobId);
    }

    internal int? Number(Guid job)
    {
        var suffix = $"-job-{job:N}.md";
        var file = List().FirstOrDefault(name => name.EndsWith(suffix, StringComparison.Ordinal));
        return file != null && int.TryParse(file.AsSpan(0, file.Length - suffix.Length), out var number) ? number : null;
    }

    public string? Read(string name)
    {
        if (!ReportName().IsMatch(name)) return null;
        var file = new FileInfo(Path.Combine(_directory, name));
        return file.Exists && file.LinkTarget is null ? File.ReadAllText(file.FullName) : null;
    }

    public string Create(string title, string description, Guid? job = null)
    {
        lock (_writer)
        {
            Directory.CreateDirectory(_directory);
            var suffix = job is Guid id ? $"-job-{id:N}.md" : "-owner-report.md";
            var max = 0;
            foreach (var path in Directory.EnumerateFiles(_directory, "*.md"))
            {
                var name = Path.GetFileName(path);
                if (job != null && name.EndsWith(suffix, StringComparison.Ordinal)) return name;
                var dash = name.IndexOf('-');
                if (dash >= 3 && int.TryParse(name.AsSpan(0, dash), out var number)) max = Math.Max(max, number);
            }
            var next = checked(max + 1).ToString("D3");
            var report = next + suffix;
            var notes = redactor.Redact(description).ReplaceLineEndings("\n").Replace("\n", "\n    ");
            var markdown = $"""
                # {next} — {redactor.Redact(title)}

                **Status:** Open · **Type:** Slice · **Journey:** {(job.HasValue ? "J14" : "n/a")} · **Effort:** TBD

                ## Goal

                Investigate the report below and document the resolution.

                ## Requirements

                To be determined during triage.

                ## Design

                To be determined during triage.

                ## Definition of done

                - [ ] 1. Update requirements
                - [ ] 2. Update journeys
                - [ ] 3. Confirm UI designs if applicable
                - [ ] 4. Update HTML mocks if applicable
                - [ ] 5. Update the design system if applicable
                - [ ] 6. Write detailed design
                - [ ] 7. Add failing acceptance coverage, implement and run npm test
                - [ ] 8. Update status and push to main

                ## Notes

                    {notes}

                """;
            var temp = Path.Combine(_directory, Path.GetRandomFileName());
            try
            {
                File.WriteAllText(temp, markdown);
                File.Move(temp, Path.Combine(_directory, report));
            }
            finally { File.Delete(temp); }
            return report;
        }
    }
}
