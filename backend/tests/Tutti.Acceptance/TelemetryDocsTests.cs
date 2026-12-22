// Traces to: L2-244
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Telemetry;

namespace Tutti.Acceptance;

public class TelemetryDocsTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VERSION")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static List<(string Col1, string Col2, string Col3)> ParseTable(string path, string h1, string h2, string h3)
    {
        Assert.True(File.Exists(path), $"Expected documentation file at {path}");
        var lines = File.ReadAllLines(path)
            .Select(l => l.Trim())
            .Where(l => l.StartsWith('|') && l.EndsWith('|'))
            .ToList();
        Assert.True(lines.Count >= 3, $"Expected Markdown table in {path}");

        static string[] Cells(string line) =>
            line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();

        var header = Cells(lines[0]);
        Assert.Equal([h1, h2, h3], header);

        var rows = new List<(string, string, string)>();
        foreach (var line in lines.Skip(2))
        {
            var c = Cells(line);
            Assert.Equal(3, c.Length);
            Assert.False(string.IsNullOrWhiteSpace(c[0]), $"Repeated name must not be blank in {path}: {line}");
            Assert.False(string.IsNullOrWhiteSpace(c[1]), $"Second column must not be blank in {path}: {line}");
            Assert.False(string.IsNullOrWhiteSpace(c[2]), $"Description must not be blank in {path}: {line}");
            var words = c[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.True(words.Length <= 12, $"Description exceeds 12 words ({words.Length}) in {path}: '{c[2]}'");
            rows.Add((c[0], c[1], c[2]));
        }
        return rows;
    }

    [Fact]
    public async Task TelemetryAndCommandTablesMatchLiveFieldsAndWordLimit()
    {
        var root = RepoRoot();
        var telemetryRows = ParseTable(
            Path.Combine(root, "docs", "telemetry.md"),
            "Message name", "Data point name", "Description");
        var commandRows = ParseTable(
            Path.Combine(root, "docs", "commands.md"),
            "Command name", "Parameter", "Description");

        var telemetrySet = telemetryRows
            .Select(r => $"{r.Col1}:{r.Col2}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Verify live captured fields from MachineSource (1..11) and WorkSource (13..20)
        await using var node = new TestNode();
        _ = node.Server;
        var machine = node.Services.GetRequiredService<MachineSource>().Capture();
        var work = node.Services.GetRequiredService<WorkSource>().Capture();

        var apidNames = new Dictionary<int, string>
        {
            [1] = "Identity", [2] = "Lifecycle", [3] = "Process", [4] = "CPU",
            [5] = "Memory", [6] = "Runtime", [7] = "Disk", [8] = "Interfaces",
            [9] = "Membership", [10] = "Peers", [11] = "Transport", [12] = "Publisher",
            [13] = "Queue", [14] = "Job", [15] = "Workflow", [16] = "Agent",
            [17] = "Progress", [18] = "Timing", [19] = "Result", [20] = "Command",
        };

        void AssertPropsDocumented(int apid, object data)
        {
            var msg = apidNames[apid];
            if (data is Rows)
            {
                Assert.Contains($"{msg}:count", telemetrySet);
                return;
            }
            var el = JsonSerializer.SerializeToElement(data, JsonSerializerOptions.Web);
            foreach (var prop in el.EnumerateObject())
                Assert.Contains($"{msg}:{prop.Name}", telemetrySet);
        }

        foreach (var (apid, sample) in machine) AssertPropsDocumented(apid, sample.Data);
        foreach (var (apid, sample) in work) AssertPropsDocumented(apid, sample.Data);

        // Verify Publisher (12), FailureEvent (21), and CommandResponse (22)
        foreach (var f in new[] { "missed", "dropped", "errors", "sent", "periodMs", "groups", "pathMtu" })
            Assert.Contains($"Publisher:{f}", telemetrySet);
        foreach (var f in new[] { "eventType", "eventId", "utcMs", "nodeId", "operation", "jobId", "commandId", "ledgerSequence", "networkId", "peerId", "severity", "errorCode", "reason" })
            Assert.Contains($"FailureEvent:{f}", telemetrySet);
        foreach (var f in new[] { "id", "status" })
            Assert.Contains($"CommandResponse:{f}", telemetrySet);

        // Verify every command and parameterless em-dash in docs/commands.md
        var cmdPairs = commandRows
            .Select(r => $"{r.Col1}:{r.Col2}")
            .ToHashSet(StringComparer.Ordinal);
        foreach (var expected in new[]
        {
            "StopNode:—", "StartNode:—", "ProbeAgents:—",
            "UpdateSettings:settings", "CreateFactory:name",
            "Connect:networkId", "Disconnect:networkId", "Disconnect:mode",
            "RotateSecret:networkId", "SubmitJob:draft",
            "PickUpJob:jobId", "CancelJob:jobId", "RetryJob:jobId", "RetryCallback:jobId",
        })
        {
            Assert.Contains(expected, cmdPairs);
        }
    }
}
