using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Text;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Storage;

namespace Tutti.Node.Observability;

/// <summary>
/// The node's job metrics (L2-054) on the <c>Tutti.Node</c> meter: <c>job_duration_seconds</c> (a histogram of the
/// runs this node finished) and <c>job_claim_conflicts_total</c> (claims that lost to another node, slice 050/065).
/// </summary>
public sealed class NodeMetrics : IDisposable
{
    public const string MeterName = "Tutti.Node";

    /// <summary>Upper bounds of the duration buckets, in seconds: from 1 s to the 4-hour longest timeout.</summary>
    public static readonly double[] DurationBuckets = [1, 5, 15, 30, 60, 120, 300, 600, 1200, 1800, 3600, 7200, 14400];

    private readonly Meter _meter = new(MeterName);
    private readonly Histogram<double> _duration;
    private readonly Counter<long> _conflicts;
    private readonly long[] _bucketCounts = new long[DurationBuckets.Length];
    private readonly Lock _gate = new();
    private long _durationCount;
    private double _durationSum;
    private long _conflictTotal;

    public NodeMetrics()
    {
        _duration = _meter.CreateHistogram<double>("job_duration_seconds", "s", "How long the runs this node finished took.");
        _conflicts = _meter.CreateCounter<long>("job_claim_conflicts_total", description: "Claims this node lost to another node.");
    }

    public void JobFinished(TimeSpan duration)
    {
        var seconds = Math.Max(0, duration.TotalSeconds);
        lock (_gate)
        {
            _durationCount++;
            _durationSum += seconds;
            for (var i = 0; i < DurationBuckets.Length; i++)
                if (seconds <= DurationBuckets[i]) _bucketCounts[i]++;
        }
        _duration.Record(seconds);
    }

    public void ClaimConflict()
    {
        Interlocked.Increment(ref _conflictTotal);
        _conflicts.Add(1);
    }

    public (long[] Buckets, long Count, double Sum) Durations()
    {
        lock (_gate) return ((long[])_bucketCounts.Clone(), _durationCount, _durationSum);
    }

    public long ClaimConflicts => Interlocked.Read(ref _conflictTotal);

    public void Dispose() => _meter.Dispose();
}

/// <summary>Renders the node's metrics in the Prometheus text exposition format, version 0.0.4 (L2-054).</summary>
public sealed class PrometheusMetrics(MeshMetrics mesh, NodeMetrics node, PeerTable peers, NodeDatabase database, CurrentNode current)
{
    public const string ContentType = "text/plain; version=0.0.4; charset=utf-8";

    public string Render()
    {
        var text = new StringBuilder();
        Counter(text, "mesh_datagrams_sent_total", "Mesh datagrams this node sent.", mesh.SentCount);
        Counter(text, "mesh_datagrams_received_total", "Mesh datagrams this node received, valid or not.", mesh.ReceivedCount);

        Header(text, "mesh_rejected_total", "Mesh datagrams rejected before the application saw them.", "counter");
        foreach (var (reason, rejected) in mesh.RejectedTotals().OrderBy(r => r.Key, StringComparer.Ordinal))
            Line(text, $"mesh_rejected_total{{reason=\"{reason}\"}}", rejected);

        Header(text, "mesh_peers", "Known peers by status.", "gauge");
        var byStatus = peers.Snapshot().GroupBy(p => p.Status).ToDictionary(g => g.Key, g => g.Count());
        foreach (var status in Enum.GetValues<PeerStatus>())
            Line(text, $"mesh_peers{{status=\"{status.ToString().ToLowerInvariant()}\"}}", byStatus.GetValueOrDefault(status));

        Header(text, "jobs", "Jobs in the ledger by status.", "gauge");
        var jobs = JobCounts();
        foreach (var status in Enum.GetValues<JobStatus>())
            Line(text, $"jobs{{status=\"{status.ToString().ToLowerInvariant()}\"}}", jobs.GetValueOrDefault(status.ToString()));

        Header(text, "job_duration_seconds", "How long the runs this node finished took.", "histogram");
        var (buckets, count, sum) = node.Durations();
        for (var i = 0; i < buckets.Length; i++)
            Line(text, $"job_duration_seconds_bucket{{le=\"{NodeMetrics.DurationBuckets[i].ToString(CultureInfo.InvariantCulture)}\"}}", buckets[i]);
        Line(text, "job_duration_seconds_bucket{le=\"+Inf\"}", count);
        text.Append("job_duration_seconds_sum ").Append(sum.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
        Line(text, "job_duration_seconds_count", count);

        Counter(text, "job_claim_conflicts_total", "Claims this node lost to another node.", node.ClaimConflicts);
        return text.ToString();
    }

    private Dictionary<string, long> JobCounts()
    {
        var counts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (current.Identity is null) return counts; // storage is not open
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT status, COUNT(*) FROM jobs GROUP BY status;";
        using var reader = command.ExecuteReader();
        while (reader.Read()) counts[reader.GetString(0)] = reader.GetInt64(1);
        return counts;
    }

    private static void Counter(StringBuilder text, string name, string help, long value)
    {
        Header(text, name, help, "counter");
        Line(text, name, value);
    }

    private static void Header(StringBuilder text, string name, string help, string type) =>
        text.Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n')
            .Append("# TYPE ").Append(name).Append(' ').Append(type).Append('\n');

    private static void Line(StringBuilder text, string series, long value) =>
        text.Append(series).Append(' ').Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
}
