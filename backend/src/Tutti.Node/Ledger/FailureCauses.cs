using Tutti.Node.Jobs;
using Tutti.Node.Worker;
using Tutti.Node.Workspaces;

namespace Tutti.Node.Ledger;

/// <summary>
/// Why a job or an attempt ended without success (L2-269): one name from a fixed list, written with the event that ended
/// it. Jobs that ended before causes were recorded, or on an older peer, get one from the summaries Tutti itself writes.
/// </summary>
// @remove-when tutti-peers drops nodes that omit Cause on terminal events and historical jobs without Cause are retired.
public static class FailureCauses
{
    public const string AgentError = "agent-error";
    public const string UsageLimit = "usage-limit";
    public const string SignIn = "sign-in";
    public const string Stalled = "stalled";
    public const string TimedOut = "timed-out";
    public const string Interrupted = "interrupted";
    public const string Checkout = "checkout";
    /// <summary>Something that the step asked for, such as the files of an earlier one, was not available (L2-287).</summary>
    public const string Inputs = "inputs";
    public const string OutputRejected = "output-rejected";
    public const string ReportedBlocker = "reported-blocker";
    /// <summary>A review-only job modified files, created commits, or pushed to the target branch (L2-338).</summary>
    public const string ReviewModified = "review-modified";
    /// <summary>An owner-configured step verification command failed or timed out (L2-339).</summary>
    public const string Check = "check";
    public const string Cancelled = "cancelled";
    public const string Unknown = "unknown";

    /// <summary>The cause of a Failed or Cancelled job, or null for any other.</summary>
    public static string? Of(JobState job) => job.Status switch
    {
        JobStatus.Cancelled => Cancelled,
        JobStatus.Failed => job.Cause ?? Infer(job.Result?.Summary, job.Result?.ExitCode),
        _ => null,
    };

    private static string Infer(string? summary, int? exitCode)
    {
        bool Starts(string text) => summary?.StartsWith(text, StringComparison.Ordinal) == true;
        if (Starts("Timed out")) return TimedOut;
        if (summary == JobWorker.InterruptedSummary || Starts("Lease expired")) return Interrupted;
        if (Starts(JobWorkspaces.CheckoutFailed)) return Checkout;
        if (summary is JobOutputReader.Missing or JobOutputReader.TooLarge or OutputSchemas.Mismatch || Starts(JobOutputReader.NotJson))
            return OutputRejected;
        return exitCode is { } code && code != 0 || Starts("The agent could not be started") ? AgentError : Unknown;
    }
}
