using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Tutti.Node.Health;
using Tutti.Node.Ledger;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Observability;

public sealed record PendingIssueItem(string Id, Guid? JobId, Guid? RunId, string Fingerprint, int Attempts, string? LastError, DateTimeOffset NextRetry);
public sealed record IssuePendingStatus(int PendingCount, PendingIssueItem[] Items);

// L2-334, L2-345. Durable issue outbox with first-error filing, (root cause, affected step) deduplication,
// occurrence counting, reopen on recurrence, independent retry with bounded exponential backoff + jitter,
// and visible pending-report flagging. Only the executing node files a report, even when peers replay the ledger.
public sealed partial class IssueStore(
    IAppDataPaths paths,
    NodeDatabase database,
    IConfiguration configuration,
    LedgerStore ledger,
    LocalLedger localLedger,
    CurrentNode current,
    Redactor redactor,
    IssuePublisher publisher,
    TimeProvider clock,
    ILogger<IssueStore> logger) : IHostedService
{
    private sealed record PendingPublish(string ReportName, string Title, string Markdown, Guid? JobId);
    private sealed record FailurePayload(
        Guid JobId,
        Guid Worker,
        Guid? RunId,
        string StepTitle,
        string Cause,
        string? ExitCode,
        int Attempt,
        DateTimeOffset OccurredAt,
        string Summary,
        string Impact,
        string? Repository);
    private sealed record OccurrenceLink(Guid JobId, Guid? RunId, Guid Worker, int Attempt, DateTimeOffset At);

    private static readonly TimeSpan[] BackoffSteps =
    [
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
    ];

    private readonly string _directory = configuration["Tutti:Issues:Directory"] ?? Path.Combine(paths.DataDirectory, "issues");
    private readonly Lock _writer = new();
    private readonly Channel<PendingPublish> _queue = Channel.CreateUnbounded<PendingPublish>(new UnboundedChannelOptions { SingleReader = true });
    private readonly SemaphoreSlim _outboxWake = new(0, int.MaxValue);
    private CancellationTokenSource? _stop;
    private Task? _loop;
    private Task? _outboxLoop;

    public Task StartAsync(CancellationToken token)
    {
        _stop = new CancellationTokenSource();
        _loop = Task.Run(() => RunPublisherAsync(_stop.Token), CancellationToken.None);
        _outboxLoop = Task.Run(() => RunOutboxAsync(_stop.Token), CancellationToken.None);
        ledger.JobChanged += OnJobChanged;
        localLedger.AttemptRecorded += OnLocalEvent;
        _outboxWake.Release();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken token)
    {
        ledger.JobChanged -= OnJobChanged;
        localLedger.AttemptRecorded -= OnLocalEvent;
        _queue.Writer.TryComplete();
        if (_stop is { } stop) await stop.CancelAsync();
        if (_loop is { } loop)
        {
            try { await loop.WaitAsync(token); }
            catch (OperationCanceledException) { }
        }
        if (_outboxLoop is { } outbox)
        {
            try { await outbox.WaitAsync(token); }
            catch (OperationCanceledException) { }
        }
        _stop?.Dispose();
        _stop = null;
    }

    private async Task RunPublisherAsync(CancellationToken token)
    {
        try
        {
            await foreach (var item in _queue.Reader.ReadAllAsync(token))
            {
                try
                {
                    await publisher.PublishAsync(_directory, item.ReportName, item.Title, item.Markdown, item.JobId,
                        RenameLocal, token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Could not publish issue {Report} to origin/main", item.ReportName);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private async Task RunOutboxAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                ProcessDueOutbox();
                var waitTask = _outboxWake.WaitAsync(token);
                var delayTask = Task.Delay(TimeSpan.FromSeconds(2), clock, token);
                await Task.WhenAny(waitTask, delayTask);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Issue outbox loop iteration failed");
            }
        }
    }

    private void RenameLocal(string oldName, string newName, string content)
    {
        lock (_writer)
        {
            var oldPath = Path.Combine(_directory, oldName);
            var newPath = Path.Combine(_directory, newName);
            var temp = Path.Combine(_directory, Path.GetRandomFileName());
            try
            {
                File.WriteAllText(temp, content);
                File.Move(temp, newPath, overwrite: true);
                if (File.Exists(oldPath) && !string.Equals(oldPath, newPath, StringComparison.Ordinal))
                    File.Delete(oldPath);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }

    private void OnLocalEvent(LedgerEvent e)
    {
        if (e is not JobRequeued { ConsumesAttempt: true } requeued) return;
        if (requeued.Attempt is null && string.IsNullOrWhiteSpace(requeued.Reason)) return;
        if (current.Identity?.NodeId is not { } me || requeued.Node != me) return;
        var job = ledger.GetJob(requeued.JobId);
        if (job is null) return;
        var cause = requeued.Attempt?.Cause ?? requeued.Reason ?? FailureCauses.Interrupted;
        var summary = requeued.Attempt?.Summary ?? requeued.Reason ?? "Attempt failed and was requeued.";
        var exit = requeued.Attempt?.ExitCode?.ToString();
        EnqueueAndTryProcess(job, me, cause, summary, exit, Math.Max(1, job.AttemptCount));
    }

    private void OnJobChanged(JobState job)
    {
        if (job.Status != JobStatus.Failed || job.Node is not Guid worker || worker != current.Identity?.NodeId) return;
        EnqueueAndTryProcess(job, worker, FailureCauses.Of(job) ?? FailureCauses.Unknown, job.Result?.Summary ?? "No summary",
            job.Result?.ExitCode?.ToString(), Math.Max(1, job.AttemptCount));
    }

    private void EnqueueAndTryProcess(JobState job, Guid worker, string cause, string rawSummary, string? exitCode, int attempt)
    {
        try
        {
            var runId = FindRunId(job.JobId);
            var stepTitle = string.IsNullOrWhiteSpace(job.Draft.Title) ? job.JobId.ToString() : job.Draft.Title.Trim();
            var fingerprint = ComputeFingerprint(cause, stepTitle);
            var outboxId = $"{job.JobId:N}:{attempt}:{Normalize(cause)}";
            var summary = redactor.Redact(rawSummary);
            if (summary.Length > 4096) summary = summary[..4096];
            var repo = job.Draft.Repository is { } r ? $"{r.Url}@{r.Ref ?? "HEAD"}" : null;
            var impact = runId is { } rid
                ? $"Step \"{stepTitle}\" in workflow {rid}; downstream dependent steps stay Blocked until resolved."
                : $"Standalone job \"{stepTitle}\" ({job.JobId}).";
            var payload = new FailurePayload(job.JobId, worker, runId, stepTitle, cause, exitCode, attempt,
                job.CompletedAt ?? clock.GetUtcNow(), summary, impact, repo);
            var nowMs = clock.GetUtcNow().ToUnixTimeMilliseconds();

            using (var connection = database.Open())
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = """
                    INSERT OR IGNORE INTO issue_outbox (id, fingerprint, job_id, run_id, payload, state, attempts, next_retry, created_at, updated_at)
                    VALUES ($id, $fp, $job, $run, $payload, 'pending', 0, $now, $now, $now);
                    """;
                cmd.Parameters.AddWithValue("$id", outboxId);
                cmd.Parameters.AddWithValue("$fp", fingerprint);
                cmd.Parameters.AddWithValue("$job", job.JobId.ToString());
                cmd.Parameters.AddWithValue("$run", (object?)runId?.ToString() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$payload", JsonSerializer.Serialize(payload));
                cmd.Parameters.AddWithValue("$now", nowMs);
                cmd.ExecuteNonQuery();
            }
            // Attempt immediately so healthy local nodes file synchronously; IO failures remain queued for independent retry.
            ProcessDueOutbox();
            _outboxWake.Release();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not enqueue failure issue for job {JobId}", job.JobId);
        }
    }

    internal void ProcessDueOutbox()
    {
        List<(string Id, string Fingerprint, string Payload, int Attempts)> due = [];
        var nowMs = clock.GetUtcNow().ToUnixTimeMilliseconds();
        using (var connection = database.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT id, fingerprint, payload, attempts
                FROM issue_outbox
                WHERE state = 'pending' AND next_retry <= $now
                ORDER BY created_at
                LIMIT 32;
                """;
            cmd.Parameters.AddWithValue("$now", nowMs);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                due.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3)));
        }

        foreach (var row in due)
        {
            try
            {
                var payload = JsonSerializer.Deserialize<FailurePayload>(row.Payload)!;
                UpsertFailureReport(row.Fingerprint, payload);
                using var connection = database.Open();
                using var done = connection.CreateCommand();
                done.CommandText = "UPDATE issue_outbox SET state = 'done', last_error = NULL, updated_at = $now WHERE id = $id;";
                done.Parameters.AddWithValue("$now", clock.GetUtcNow().ToUnixTimeMilliseconds());
                done.Parameters.AddWithValue("$id", row.Id);
                done.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                var delay = NextBackoff(row.Attempts);
                var nextMs = clock.GetUtcNow().Add(delay).ToUnixTimeMilliseconds();
                var err = redactor.Redact(ex.Message);
                using var connection = database.Open();
                using var retry = connection.CreateCommand();
                retry.CommandText = """
                    UPDATE issue_outbox
                    SET attempts = attempts + 1, next_retry = $next, last_error = $err, updated_at = $now
                    WHERE id = $id;
                    """;
                retry.Parameters.AddWithValue("$next", nextMs);
                retry.Parameters.AddWithValue("$err", err.Length > 500 ? err[..500] : err);
                retry.Parameters.AddWithValue("$now", clock.GetUtcNow().ToUnixTimeMilliseconds());
                retry.Parameters.AddWithValue("$id", row.Id);
                retry.ExecuteNonQuery();
                logger.LogWarning(ex, "Deferred issue outbox item {Id}; next retry in {Delay}", row.Id, delay);
            }
        }
    }

    private static TimeSpan NextBackoff(int attempts)
    {
        var baseDelay = BackoffSteps[Math.Min(Math.Max(0, attempts), BackoffSteps.Length - 1)];
        var jitter = 0.8 + Random.Shared.NextDouble() * 0.4;
        return TimeSpan.FromMilliseconds(baseDelay.TotalMilliseconds * jitter);
    }

    private string UpsertFailureReport(string fingerprint, FailurePayload payload)
    {
        lock (_writer)
        {
            Directory.CreateDirectory(_directory);
            string? existingReport = null;
            var existingOccurrences = 0;
            var existingLinks = new List<OccurrenceLink>();
            var firstSeenMs = payload.OccurredAt.ToUnixTimeMilliseconds();

            using (var connection = database.Open())
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT report_name, occurrences, first_seen, links_json FROM issue_fingerprints WHERE fingerprint = $fp;";
                cmd.Parameters.AddWithValue("$fp", fingerprint);
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    existingReport = reader.GetString(0);
                    existingOccurrences = reader.GetInt32(1);
                    firstSeenMs = reader.GetInt64(2);
                    existingLinks = JsonSerializer.Deserialize<List<OccurrenceLink>>(reader.GetString(3)) ?? [];
                }
            }

            if (existingReport is not null)
            {
                if (existingLinks.Any(l => l.JobId == payload.JobId && l.Attempt == payload.Attempt))
                    return existingReport;

                var path = Path.Combine(_directory, existingReport);
                if (File.Exists(path))
                {
                    var text = File.ReadAllText(path);
                    var count = existingOccurrences + 1;
                    var reopened = false;
                    if (Regex.IsMatch(text, @"\*\*Status:\*\*\s*(Completed|Closed)\b", RegexOptions.IgnoreCase))
                    {
                        text = Regex.Replace(text, @"\*\*Status:\*\*\s*(Completed|Closed)\b", "**Status:** Open", RegexOptions.IgnoreCase);
                        reopened = true;
                    }
                    text = Regex.IsMatch(text, @"Occurrences:\s*\d+")
                        ? Regex.Replace(text, @"Occurrences:\s*\d+", $"Occurrences: {count}")
                        : text + $"\nOccurrences: {count}\n";
                    var linkLine = $"- {payload.OccurredAt:O} · job `{payload.JobId}` (attempt {payload.Attempt})" +
                        (payload.RunId is { } rid ? $" · run `{rid}`" : "") +
                        $" · worker `{payload.Worker}`" +
                        (reopened ? " · **Reopened on recurrence**" : "");
                    text = text.TrimEnd() + "\n" + linkLine + "\n";

                    var temp = Path.Combine(_directory, Path.GetRandomFileName());
                    try
                    {
                        File.WriteAllText(temp, text);
                        File.Move(temp, path, overwrite: true);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }

                    existingLinks.Add(new(payload.JobId, payload.RunId, payload.Worker, payload.Attempt, payload.OccurredAt));
                    using (var connection = database.Open())
                    using (var update = connection.CreateCommand())
                    {
                        update.CommandText = """
                            UPDATE issue_fingerprints
                            SET status = 'Open', occurrences = $occ, last_seen = $last, links_json = $links
                            WHERE fingerprint = $fp;
                            """;
                        update.Parameters.AddWithValue("$occ", count);
                        update.Parameters.AddWithValue("$last", payload.OccurredAt.ToUnixTimeMilliseconds());
                        update.Parameters.AddWithValue("$links", JsonSerializer.Serialize(existingLinks));
                        update.Parameters.AddWithValue("$fp", fingerprint);
                        update.ExecuteNonQuery();
                    }
                    if (publisher.CanPublish(_directory))
                        _queue.Writer.TryWrite(new(existingReport, redactor.Redact($"Investigate {payload.Cause} on {payload.StepTitle}"), text, payload.JobId));
                    return existingReport;
                }
            }

            var title = redactor.Redact($"Investigate failed job {payload.JobId}");
            if (title.Length > 160) title = title[..160];
            var link = new OccurrenceLink(payload.JobId, payload.RunId, payload.Worker, payload.Attempt, payload.OccurredAt);
            var links = new List<OccurrenceLink> { link };
            var details = $"""
                Job: {payload.JobId}
                {(payload.RunId is { } rId ? $"Run: {rId}" : "Run: standalone")}
                Step: {payload.StepTitle}
                Worker: {payload.Worker}
                Tutti version: {HealthReport.Version}
                Completed: {payload.OccurredAt:O}
                Attempts: {payload.Attempt}
                Cause: {payload.Cause}
                Exit code: {payload.ExitCode ?? "unknown"}
                Owner: Unassigned
                Occurrences: 1

                ## Impact
                {payload.Impact}

                ## Reproduction
                {(payload.Repository is not null ? $"Repository: {payload.Repository}\n" : "")}Re-run step "{payload.StepTitle}" with sanitized inputs and observe cause `{payload.Cause}`.

                ## Regression test requirement
                Add an automated test reproducing `{payload.Cause}` on "{payload.StepTitle}" verifying downstream steps stay Blocked, checkpoints persist, and resume runs exactly once.

                ## Sanitized diagnostics
                {payload.Summary}

                ## Occurrences
                - {payload.OccurredAt:O} · job `{payload.JobId}` (attempt {payload.Attempt}){(payload.RunId is { } run ? $" · run `{run}`" : "")} · worker `{payload.Worker}`
                """;
            var report = Create(title, details, payload.JobId);
            using (var connection = database.Open())
            using (var insert = connection.CreateCommand())
            {
                insert.CommandText = """
                    INSERT OR REPLACE INTO issue_fingerprints (fingerprint, report_name, status, occurrences, first_seen, last_seen, links_json)
                    VALUES ($fp, $report, 'Open', 1, $first, $last, $links);
                    """;
                insert.Parameters.AddWithValue("$fp", fingerprint);
                insert.Parameters.AddWithValue("$report", report);
                insert.Parameters.AddWithValue("$first", firstSeenMs);
                insert.Parameters.AddWithValue("$last", payload.OccurredAt.ToUnixTimeMilliseconds());
                insert.Parameters.AddWithValue("$links", JsonSerializer.Serialize(links));
                insert.ExecuteNonQuery();
            }
            return report;
        }
    }

    public IssuePendingStatus PendingStatus()
    {
        var items = new List<PendingIssueItem>();
        using (var connection = database.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT id, job_id, run_id, fingerprint, attempts, last_error, next_retry
                FROM issue_outbox
                WHERE state = 'pending'
                ORDER BY created_at;
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new(
                    reader.GetString(0),
                    reader.IsDBNull(1) ? null : Guid.Parse(reader.GetString(1)),
                    reader.IsDBNull(2) ? null : Guid.Parse(reader.GetString(2)),
                    reader.GetString(3),
                    reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(6))));
            }
        }
        return new(items.Count, [.. items]);
    }

    internal int PendingForRun(Guid runId)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM issue_outbox WHERE state = 'pending' AND run_id = $run;";
        cmd.Parameters.AddWithValue("$run", runId.ToString());
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private Guid? FindRunId(Guid jobId)
    {
        using var connection = database.Open();
        return Jobs.ArtifactStore.WorkflowFor(connection, null, jobId);
    }

    private static string ComputeFingerprint(string cause, string stepTitle)
    {
        var key = $"{Normalize(cause)}|{Normalize(stepTitle)}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    private static string Normalize(string value) =>
        Regex.Replace(value.Trim().ToLowerInvariant(), @"\s+", " ");

    [GeneratedRegex(@"^[0-9]{3,}-(?:job-[a-f0-9]{32}|owner-report)\.md\z")]
    private static partial Regex ReportName();

    public string[] List() => Directory.Exists(_directory)
        ? Directory.EnumerateFiles(_directory, "*.md").Select(path => Path.GetFileName(path))
            .Where(name => ReportName().IsMatch(name)).OrderDescending().ToArray()
        : [];

    // A report can observe the committed failure before JobChanged has finished.
    internal int? LocalFailureNumber(JobState job)
    {
        if (Number(job.JobId) is int number) return number;
        OnJobChanged(job);
        return Number(job.JobId);
    }

    internal int? Number(Guid job)
    {
        var suffix = $"-job-{job:N}.md";
        var file = List().FirstOrDefault(name => name.EndsWith(suffix, StringComparison.Ordinal));
        if (file is null)
        {
            using var connection = database.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT report_name FROM issue_fingerprints WHERE instr(links_json, $job) > 0 LIMIT 1;";
            cmd.Parameters.AddWithValue("$job", job.ToString());
            file = cmd.ExecuteScalar() as string;
        }
        return file != null && int.TryParse(file.AsSpan(0, file.IndexOf('-')), out var number) ? number : null;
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
            finally { if (File.Exists(temp)) File.Delete(temp); }
            if (publisher.CanPublish(_directory))
                _queue.Writer.TryWrite(new(report, redactor.Redact(title), markdown, job));
            return report;
        }
    }
}
