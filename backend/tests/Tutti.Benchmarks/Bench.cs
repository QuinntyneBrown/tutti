using System.Text.Json;
using Xunit.Abstractions;

namespace Tutti.Benchmarks;

/// <summary>Shared helpers: the TUTTI_BENCH gate, percentiles, and a results file the detailed design quotes.</summary>
internal static class Bench
{
    public static bool Enabled => Environment.GetEnvironmentVariable("TUTTI_BENCH") == "1";

    public static int Setting(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value > 0 ? value : fallback;

    public static double Percentile(IReadOnlyCollection<double> values, double p)
    {
        var sorted = values.Order().ToArray();
        return sorted[Math.Clamp((int)Math.Ceiling(p / 100 * sorted.Length) - 1, 0, sorted.Length - 1)];
    }

    /// <summary>Writes the measurements to the output and to <c>bench-results/&lt;name&gt;.json</c> in the working folder.</summary>
    public static void Report(ITestOutputHelper output, string name, object results)
    {
        var json = JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true });
        output.WriteLine($"{name}: {json}");
        var folder = Environment.GetEnvironmentVariable("TUTTI_BENCH_RESULTS") ?? Path.Combine(Directory.GetCurrentDirectory(), "bench-results");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{name}.json"), json);
    }
}
