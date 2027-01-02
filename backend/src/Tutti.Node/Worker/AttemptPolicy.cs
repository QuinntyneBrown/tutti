using Tutti.Node.Ledger;

namespace Tutti.Node.Worker;

/// <summary>
/// The one place that decides what a failed attempt means (L2-270): when repair starts.
/// </summary>
public static class AttemptPolicy
{
    internal static bool ConnectorFailure(string? text) => text is not null &&
        new[] { "tools/call", "MCP", "connector", "tool server", "HTTP ", "HTTP/", "Magic Patterns", "BLK-MP-" }
            .Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)) &&
        new[] { "403", "Forbidden", "429", "rate limit", "timed out", "unavailable", "connection reset", "502", "503", "504" }
            .Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));

    /// <summary>The wait after the first, second and every later failed attempt.</summary>
    public static readonly IReadOnlyList<TimeSpan> Waits = [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10)];

    /// <summary>Up to this share is added to a wait, so jobs that failed together don't all come back together.</summary>
    public const double Jitter = 0.2;

    // Delay repeated attempts without ever exhausting the work.
    public static DateTimeOffset NextAttempt(JobState job, DateTimeOffset now, double random)
    {
        var wait = Waits[Math.Min(job.AttemptCount, Waits.Count - 1)];
        return now + wait * (1 + Jitter * random);
    }

    /// <summary>
    /// The wait after a run that a crash or a lost computer ended (L2-361). The first one goes on at once. A job that is
    /// interrupted again and again may be what brings the node down, so others get time to finish in between.
    /// </summary>
    public static DateTimeOffset? AfterInterruption(IEnumerable<LedgerEvent> before, DateTimeOffset now, double random)
    {
        var row = 0;
        foreach (var e in before)
            if (e is JobRequeued { ConsumesAttempt: true } ended) row = ended.Attempt?.Cause == FailureCauses.Interrupted ? row + 1 : 0;
        return row == 0 ? null : now + Waits[Math.Min(row, Waits.Count) - 1] * (1 + Jitter * random);
    }
}
