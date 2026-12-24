using System.Globalization;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Node.Worker;

namespace Tutti.Node.Updates;

public sealed record UpdateJob(Guid JobId, string Title);

/// <summary>An update that is ready to install (L2-279): the jobs it waits for, or when it is tried again after its wait ran out.</summary>
public sealed record WaitingUpdate(string Version, IReadOnlyList<UpdateJob> Jobs, DateTimeOffset? RetryAt = null);

/// <summary>
/// Drains this computer before an update restarts it (L2-279). The installer and the node share the folder
/// <c>update</c> in the data folder, which works the same on every system and needs no session:
/// <list type="bullet">
/// <item><c>request</c> — "drain &lt;version&gt;", touched every few seconds by the installer while it waits, or
/// "later &lt;version&gt; &lt;Unix seconds&gt;" between two tries.</item>
/// <item><c>status</c> — "&lt;version&gt; &lt;jobs left&gt;", written here.</item>
/// <item><c>now</c> — asks the installer not to wait any longer.</item>
/// <item><c>node</c> — this process, so the installer knows that a node is there to answer.</item>
/// </list>
/// </summary>
public sealed class UpdateWatch(IAppDataPaths paths, JobWorker worker, LedgerStore store, Presence.AnnounceSignal announce,
    IRealtimeNotifier realtime, TimeProvider time, ILogger<UpdateWatch> logger) : BackgroundService
{
    public static readonly TimeSpan Poll = TimeSpan.FromSeconds(2);

    /// <summary>A request not touched for this long was left behind by an installer that died.</summary>
    public static readonly TimeSpan Stale = TimeSpan.FromMinutes(1);

    private readonly string _folder = Path.Combine(paths.DataDirectory, "update");
    private IDisposable? _hold;
    private volatile WaitingUpdate? _waiting;
    private string? _status;

    public WaitingUpdate? Waiting => _waiting;

    /// <summary>The owner chose Update now. False when no update waits.</summary>
    public bool InstallNow()
    {
        if (_waiting is null) return false;
        File.WriteAllText(Path.Combine(_folder, "now"), "");
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            Write("node", Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            while (true)
            {
                try { Look(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.LogDebug(ex, "The update folder is busy"); }
                await Task.Delay(Poll, time, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { logger.LogWarning(ex, "Updates can't wait for jobs: the update folder is not available"); }
        finally { _hold?.Dispose(); }
    }

    private void Look()
    {
        var (version, retryAt) = Request();
        if (version is not null && retryAt is null)
        {
            if (_hold is null)
            {
                _hold = worker.Hold();
                logger.LogInformation("Update {Version} is ready: finishing {Count} running jobs and taking no new ones", version, worker.RunningCount);
                announce.Now();
            }
            // A claim still being decided can become a run, so it counts too.
            var status = $"{version} {worker.RunningCount + worker.ClaimingCount}";
            if (status != _status || !File.Exists(Path.Combine(_folder, "status"))) Write("status", status);
            _status = status;
        }
        else if (_hold is not null)
        {
            _hold.Dispose();
            (_hold, _status) = (null, null);
            logger.LogInformation("The update no longer waits: taking jobs again");
            announce.Now();
        }
        var next = version is null ? null : new WaitingUpdate(version, retryAt is null
            ? worker.RunningJobIds.Select(id => new UpdateJob(id, store.GetJob(id)?.Draft.Title ?? "")).OrderBy(j => j.Title, StringComparer.Ordinal).ToList()
            : [], retryAt);
        if (Same(next, _waiting)) return;
        _waiting = next;
        realtime.Publish(["node"]);
    }

    private static bool Same(WaitingUpdate? a, WaitingUpdate? b) =>
        a is null || b is null ? a == b : a.Version == b.Version && a.RetryAt == b.RetryAt && a.Jobs.SequenceEqual(b.Jobs);

    private (string? Version, DateTimeOffset? RetryAt) Request()
    {
        var file = Path.Combine(_folder, "request");
        if (!File.Exists(file)) return default;
        var now = time.GetUtcNow();
        var words = File.ReadAllText(file).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words is ["drain", var version] && now - File.GetLastWriteTimeUtc(file) < Stale) return (version, null);
        if (words is ["later", var next, var at] && long.TryParse(at, CultureInfo.InvariantCulture, out var seconds)
            && DateTimeOffset.FromUnixTimeSeconds(seconds) is var retry && now < retry + Stale) return (next, retry);
        return default;
    }

    private void Write(string name, string text)
    {
        var file = Path.Combine(_folder, name);
        File.WriteAllText(file + ".tmp", text + "\n");
        File.Move(file + ".tmp", file, overwrite: true);
    }
}
