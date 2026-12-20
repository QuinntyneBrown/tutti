using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace Tutti.Node.Worker;

/// <summary>One recorded line of a job's output, with the time it was written.</summary>
public sealed record OutputLine(DateTimeOffset At, string Text);

/// <summary>
/// What <see cref="OutputLog.Subscribe"/> returns: the lines recorded so far and, while the run is active on
/// this node, a channel of the lines that follow (completed when the run ends). Dispose to stop listening.
/// </summary>
public sealed class OutputSubscription(IReadOnlyList<OutputLine> snapshot, ChannelReader<OutputLine>? live, Action dispose) : IDisposable
{
    public IReadOnlyList<OutputLine> Snapshot { get; } = snapshot;

    /// <summary>Null when no run of the job is active here: the snapshot is all there is.</summary>
    public ChannelReader<OutputLine>? Live { get; } = live;

    public void Dispose() => dispose();
}

/// <summary>
/// The jobs' output logs, <c>&lt;data&gt;/output/&lt;jobId&gt;.log</c> (L2-030, L2-019): one line per output line,
/// "<c>time</c>\t<c>text</c>". Each log keeps at most <see cref="MaxBytes"/>; past it the oldest lines are dropped
/// behind a <see cref="TruncatedMarker"/> line (L2-019 AC2). Logs are deleted <see cref="Retention"/> after their
/// last write. While a run is active, new lines also go to subscribers (L2-038 AC1). One lock guards it all, so a
/// subscriber's snapshot and live lines never overlap or miss a line.
/// </summary>
public sealed class OutputLog(Storage.IAppDataPaths paths, TimeProvider time)
{
    public const long MaxBytes = 10L * 1024 * 1024;

    /// <summary>A log past <see cref="MaxBytes"/> is cut to this, so it is rewritten about once per MiB of output.</summary>
    public const long TrimToBytes = 9L * 1024 * 1024;

    public const string TruncatedMarker = "Output truncated";
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, List<Channel<OutputLine>>> _active = [];

    public string Folder => Path.Combine(paths.DataDirectory, "output");

    public string PathFor(Guid jobId) => Path.Combine(Folder, jobId.ToString("N") + ".log");

    /// <summary>A run of the job starts on this node: subscribers from now on get live lines.</summary>
    public void Begin(Guid jobId)
    {
        lock (_gate) _active.TryAdd(jobId, []);
    }

    /// <summary>The run ended: every subscriber's channel completes.</summary>
    public void End(Guid jobId)
    {
        lock (_gate)
        {
            if (!_active.Remove(jobId, out var subscribers)) return;
            foreach (var channel in subscribers) channel.Writer.TryComplete();
        }
    }

    public bool IsActive(Guid jobId)
    {
        lock (_gate) return _active.ContainsKey(jobId);
    }

    /// <summary>Records one (already redacted) line and passes it to the live subscribers.</summary>
    public void Append(Guid jobId, string text)
    {
        var line = new OutputLine(time.GetUtcNow(), text);
        lock (_gate)
        {
            Directory.CreateDirectory(Folder);
            var path = PathFor(jobId);
            File.AppendAllText(path, Format(line));
            if (new FileInfo(path).Length > MaxBytes) Trim(path);
            if (_active.TryGetValue(jobId, out var subscribers))
                foreach (var channel in subscribers) channel.Writer.TryWrite(line);
        }
    }

    /// <summary>The recorded lines, oldest first; empty when there is no log.</summary>
    public IReadOnlyList<OutputLine> Read(Guid jobId)
    {
        lock (_gate) return ReadUnlocked(jobId);
    }

    /// <summary>The recorded texts, one per line, for <c>text/plain</c> readers.</summary>
    public string ReadText(Guid jobId)
    {
        var text = new StringBuilder();
        foreach (var line in Read(jobId)) text.Append(line.Text).Append('\n');
        return text.ToString();
    }

    public OutputSubscription Subscribe(Guid jobId)
    {
        lock (_gate)
        {
            var snapshot = ReadUnlocked(jobId);
            if (!_active.TryGetValue(jobId, out var subscribers)) return new OutputSubscription(snapshot, null, () => { });
            var channel = Channel.CreateUnbounded<OutputLine>(new UnboundedChannelOptions { SingleReader = true });
            subscribers.Add(channel);
            return new OutputSubscription(snapshot, channel.Reader, () =>
            {
                lock (_gate) subscribers.Remove(channel);
            });
        }
    }

    /// <summary>Deletes logs last written more than <see cref="Retention"/> before <paramref name="now"/>; returns how many.</summary>
    public int Sweep(DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!Directory.Exists(Folder)) return 0;
            var deleted = 0;
            foreach (var file in Directory.EnumerateFiles(Folder, "*.log"))
            {
                if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var id) && _active.ContainsKey(id)) continue;
                if (now - File.GetLastWriteTimeUtc(file) <= Retention) continue;
                try { File.Delete(file); deleted++; }
                catch (IOException) { } // in use; the next sweep tries again
            }
            return deleted;
        }
    }

    private List<OutputLine> ReadUnlocked(Guid jobId)
    {
        var path = PathFor(jobId);
        return File.Exists(path) ? File.ReadAllLines(path).Select(Parse).ToList() : [];
    }

    /// <summary>Keeps the newest lines that fit in <see cref="TrimToBytes"/>, behind the truncation marker.</summary>
    private void Trim(string path)
    {
        var lines = File.ReadAllLines(path);
        var budget = TrimToBytes - Encoding.UTF8.GetByteCount(Format(new OutputLine(time.GetUtcNow(), TruncatedMarker)));
        var first = lines.Length;
        while (first > 0)
        {
            var size = Encoding.UTF8.GetByteCount(lines[first - 1]) + 1;
            if (size > budget) break;
            budget -= size;
            first--;
        }
        var kept = new StringBuilder(Format(new OutputLine(time.GetUtcNow(), TruncatedMarker)));
        for (var i = first; i < lines.Length; i++) kept.Append(lines[i]).Append('\n');
        File.WriteAllText(path, kept.ToString());
    }

    private static string Format(OutputLine line) =>
        line.At.UtcDateTime.ToString("O", CultureInfo.InvariantCulture) + "\t" + line.Text + "\n";

    private static OutputLine Parse(string raw)
    {
        var tab = raw.IndexOf('\t');
        if (tab > 0 && DateTimeOffset.TryParse(raw[..tab], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at))
            return new OutputLine(at, raw[(tab + 1)..]);
        return new OutputLine(default, raw); // a line written before times were recorded
    }
}

/// <summary>Deletes output logs past their retention at start-up and every hour (L2-019).</summary>
public sealed class OutputJanitor(OutputLog output, TimeProvider time, ILogger<OutputJanitor> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = output.Sweep(time.GetUtcNow());
                if (deleted > 0) logger.LogInformation("Deleted {Count} output logs older than {Days} days", deleted, OutputLog.Retention.TotalDays);
            }
            catch (Exception ex) { logger.LogWarning(ex, "Could not clean up output logs"); }

            try { await Task.Delay(Interval, time, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
