using Tutti.Node.Settings;

namespace Tutti.Node.Ledger;

/// <summary>
/// Ledger retention (L2-019): a minute after start-up and then every hour, compacts each finished job that last changed
/// more than <see cref="NodeSettings.RetentionDays"/> ago into one <see cref="JobSnapshot"/>.
/// </summary>
public sealed class LedgerCompaction(
    LedgerStore store,
    NodeSettingsStore settings,
    TimeProvider time,
    ILogger<LedgerCompaction> logger) : BackgroundService
{
    public static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRun, time, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try { CompactNow(); }
                catch (Exception ex) { logger.LogWarning(ex, "Ledger compaction failed"); }
                await Task.Delay(Interval, time, stoppingToken);
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Compacts every finished job past the retention period. Returns how many were compacted.</summary>
    public int CompactNow()
    {
        var days = settings.Current.RetentionDays;
        var cutoff = HybridTimestamp.Pack(time.GetUtcNow().AddDays(-days).ToUnixTimeMilliseconds(), 0);
        var compacted = store.CompactionCandidates(cutoff).Count(store.Compact);
        if (compacted > 0) logger.LogInformation("Compacted {Count} jobs that ended more than {Days} days ago", compacted, days);
        return compacted;
    }
}
