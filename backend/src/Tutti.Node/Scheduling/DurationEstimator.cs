using System.Text.Json;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Scheduling;

public sealed record DurationEstimate(double Seconds, double RemainingSeconds, int Samples, string Source, string Confidence);

// One immutable sample set per forecast. Only aggregate evidence leaves the owner API.
public sealed class DurationEstimator
{
    private readonly Dictionary<(string Source, string? Title, string? Repo, string? Agent, Guid? Node), List<double>> groups = [];
    private readonly double fallback;

    public DurationEstimator(NodeDatabase db, IConfiguration configuration)
    {
        fallback = Math.Clamp(configuration.GetValue("Tutti:Planning:DefaultMinutes", 30), 1, 1440) * 60;
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT state FROM jobs WHERE status='Succeeded' ORDER BY updated_hlc DESC LIMIT 1000
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var job = JsonSerializer.Deserialize<JobState>(reader.GetString(0), LedgerJson.Options)!;
            if (job.StartedAt is not { } start || job.CompletedAt is not { } end || end <= start) continue;
            foreach (var key in Keys(job.Draft, job.Node))
            {
                if (!groups.TryGetValue(key, out var samples)) groups[key] = samples = [];
                samples.Add((end - start).TotalSeconds);
            }
        }
        foreach (var samples in groups.Values) samples.Sort();
    }

    private static IEnumerable<(string Source, string? Title, string? Repo, string? Agent, Guid? Node)> Keys(JobDraft draft, Guid? node)
    {
        var agent = string.Join(",", draft.RequiredCapabilities.Where(c => c.StartsWith("agent:", StringComparison.Ordinal)).Order()) + "/" + draft.ModelTier;
        var repo = draft.Repository?.Url;
        if (node.HasValue) yield return ("step on computer", draft.Title, repo, agent, node);
        yield return ("step", draft.Title, repo, agent, null);
        if (repo != null) yield return ("repository and agent", null, repo, agent, null);
        yield return ("agent requirements", null, null, agent, null);
        yield return ("factory", null, null, null, null);
    }

    public DurationEstimate Estimate(JobDraft draft, Guid? node, double elapsed = 0)
    {
        foreach (var key in Keys(draft, node))
        {
            if (!groups.TryGetValue(key, out var values)) continue;
            var n = values.Count;
            var median = (values[(n - 1) / 2] + values[n / 2]) / 2;
            var confidence = n >= 5 && key.Source.StartsWith("step", StringComparison.Ordinal) ? "high" :
                n >= 3 && key.Source != "factory" ? "medium" : "low";
            return new(median, Math.Max(0, median - elapsed), n, key.Source, confidence);
        }
        return new(fallback, Math.Max(0, fallback - elapsed), 0, "default", "low");
    }
}
