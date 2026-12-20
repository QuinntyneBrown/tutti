// Traces to: L2-032 AC5 (the preamble includes each dependency's ID, title, result summary and branch)
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class DependencyContextTests : IAsyncDisposable
{
    private readonly TestNode _node = new();

    public ValueTask DisposeAsync() => _node.DisposeAsync();

    /// <summary>A job that already succeeded here with a summary and a pushed branch.</summary>
    private Guid Succeeded(string title, string summary, string? branch)
    {
        var ledger = _node.Services.GetRequiredService<LocalLedger>();
        var created = ledger.Record(new JobCreated { JobId = Guid.NewGuid(), Draft = new JobDraft { Kind = JobKind.Design, Title = title, Prompt = $"{title} {Guid.NewGuid()}" } });
        ledger.Record(new JobClaimed { JobId = created.JobId, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = created.JobId, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = created.JobId, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded, Summary = summary, ExitCode = 0, Branch = branch });
        return created.JobId;
    }

    // L2-032 AC5: when B starts, its preamble includes each dependency's job ID, title, result summary and branch.
    [Fact]
    public async Task The_preamble_carries_each_dependencys_result()
    {
        _ = _node.Server;
        var design = Succeeded("Design CSV export", "Wrote docs/csv-export.md: one endpoint, streamed rows.", "tutti/design-csv");
        var schema = Succeeded("Draft the schema", "Added the invoices view.", null);
        await _node.InstallFakeAgentAsync();

        var response = await (await _node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Implement CSV export", ["prompt"] = "Build it.",
            ["dependsOn"] = new JsonArray(design.ToString(), schema.ToString()),
        });
        response.EnsureSuccessStatusCode();
        var runner = _node.Services.GetRequiredService<FakeAgentRunner>();
        await TestNode.Eventually(() => !runner.Runs.IsEmpty);

        var prompt = string.Join("\n", runner.Runs.Single().Arguments);
        Assert.Contains($"""
            This job runs after these jobs, which succeeded:

            - Job {design} ("Design CSV export")
              Branch: tutti/design-csv
              Summary: Wrote docs/csv-export.md: one endpoint, streamed rows.
            - Job {schema} ("Draft the schema")
              Branch: none
              Summary: Added the invoices view.
            """.ReplaceLineEndings("\n"), prompt.ReplaceLineEndings("\n"));
        Assert.True(prompt.IndexOf("Build it.", StringComparison.Ordinal) > prompt.IndexOf("Draft the schema", StringComparison.Ordinal));
    }
}
