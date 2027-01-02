using System.Text;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Security;

namespace Tutti.Node.Worker;

/// <summary>Runs owner-configured step verification commands in order (L2-339).</summary>
internal static class StepChecks
{
    internal sealed record Outcome(IReadOnlyList<JobCheckResult> Results, JobCheckResult? Failed);

    public static async Task<Outcome> RunAsync(
        IReadOnlyList<JobCheck> checks,
        string workspace,
        Guid job,
        IProcessRunner processes,
        Redactor redactor,
        TimeProvider time,
        CancellationToken ct)
    {
        var results = new List<JobCheckResult>(checks.Count);
        foreach (var check in checks)
        {
            var start = time.GetTimestamp();
            var tail = new StringBuilder();
            var gate = new Lock();
            var (file, args) = OperatingSystem.IsWindows()
                ? ("cmd.exe", new[] { "/d", "/s", "/c", check.Command })
                : ("/bin/sh", new[] { "-c", check.Command });
            var spec = new ProcessSpec(file, args, workspace, TimeSpan.FromSeconds(check.TimeoutSeconds)) { Scope = job };
            var run = await processes.RunAsync(spec, line =>
            {
                var safe = redactor.Redact(line);
                lock (gate)
                {
                    if (tail.Length > 0) tail.Append('\n');
                    tail.Append(safe);
                    if (tail.Length > JobWorker.SummaryLength * 2)
                        tail.Remove(0, tail.Length - JobWorker.SummaryLength);
                }
                return ValueTask.CompletedTask;
            }, ct);
            var elapsedMs = Math.Max(0, (long)time.GetElapsedTime(start).TotalMilliseconds);
            string output;
            lock (gate)
                output = tail.Length <= JobWorker.SummaryLength
                    ? tail.ToString()
                    : tail.ToString(tail.Length - JobWorker.SummaryLength, JobWorker.SummaryLength);
            var passed = run.Started && !run.TimedOut && run.ExitCode == 0;
            var error = !run.Started ? (run.StartError ?? "Could not start command.")
                : run.TimedOut ? $"Timed out after {check.TimeoutSeconds} s."
                : run.ExitCode != 0 ? $"Exited with code {run.ExitCode}."
                : null;
            var item = new JobCheckResult(check.Name, passed, run.Started ? run.ExitCode : null, run.TimedOut, elapsedMs, output, error);
            results.Add(item);
            if (!passed) return new Outcome(results, item);
        }
        return new Outcome(results, null);
    }
}
