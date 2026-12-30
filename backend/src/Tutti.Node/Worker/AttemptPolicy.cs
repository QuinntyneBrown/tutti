using Tutti.Node.Ledger;

namespace Tutti.Node.Worker;

/// <summary>
/// The one place that decides what a failed attempt means (L2-270): whether the job gets another one, and when.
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

    /// <summary>
    /// When the next attempt may start, or null when the job fails now: its attempts are used up, or another one would
    /// end the same way.
    /// </summary>
    /// <param name="random">From 0 to 1, for the jitter.</param>
    public static DateTimeOffset? NextAttempt(JobState job, string cause, DateTimeOffset now, double random,
        string? diagnostic = null, string? resolvedModel = null, string? agent = null)
    {
        if (job.AttemptCount + 1 >= job.Draft.MaxAttempts) return null;
        // L2-270 AC8. Earlier lines can quote a refusal unrelated to the exit.
        if (cause == FailureCauses.AgentError && agent == "codex" && diagnostic is not null)
        {
            var tail = diagnostic.AsSpan().TrimEnd();
            var last = tail[(tail.LastIndexOf('\n') + 1)..].TrimStart();
            if (last.StartsWith("Invalid prompt: your prompt was flagged as potentially violating our usage policy.",
                StringComparison.OrdinalIgnoreCase))
                return null;
        }
        // L2-270 AC7. A different worker or provider could still accept the requested tier.
        if (cause == FailureCauses.AgentError && job.Draft.LocalOnly &&
            job.Draft.RequiredCapabilities.Contains("agent:codex") && !string.IsNullOrWhiteSpace(resolvedModel) &&
            diagnostic?.TrimEnd().EndsWith($"The '{resolvedModel}' model is not supported when using Codex with a ChatGPT account.",
                StringComparison.OrdinalIgnoreCase) == true)
            return null;

        var again = cause switch
        {
            FailureCauses.AgentError or FailureCauses.Checkout or FailureCauses.Interrupted or FailureCauses.Stalled or FailureCauses.Check => true,
            FailureCauses.ReportedBlocker or FailureCauses.Inputs =>
                job.Draft.DedupKey == $"workflow:{job.JobId:N}" && ConnectorFailure(diagnostic),
            FailureCauses.OutputRejected => job.LastAttempt?.OutputRefused != true,
            _ => false,
        };
        if (!again) return null;
        var wait = Waits[Math.Min(job.AttemptCount, Waits.Count - 1)];
        return now + wait * (1 + Jitter * random);
    }
}
