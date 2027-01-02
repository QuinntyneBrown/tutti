// Traces to: L2-351
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Node.Ledger;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public class EvaluationTests
{
    [Fact]
    public async Task Criteria_survive_creation_and_execution_errors_past_the_attempt_limit()
    {
        await using var node = await StartAsync();
        int calls = 0;
        node.Agent.Script = (request, ct) => (++calls <= 3 ? Answers(null, 1, "missing output") : Answers("fixed"))(request, ct);
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new {
            title = "Report", prompt = "Make a report", evaluation = new[] { "Include totals" }, maxAttempts = 1
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var id = (await response.Content.ReadFromJsonAsync<JsonObject>())!["jobId"]!.GetValue<Guid>();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)?.Status == JobStatus.Succeeded, TimeSpan.FromMinutes(12));
        var job = await node.GetAsync($"/api/jobs/{id}");
        Assert.Equal("Done", job["lifecycle"]!.ToString());
        Assert.Equal("Verified", job["evaluation"]!["phase"]!.ToString());
        Assert.Contains("missing output", job["evaluation"]!["resolved"]!.ToString());
        Assert.Equal("Include totals", job["evaluation"]!["criteria"]![1]!.ToString());
        Assert.Equal(3, job["attemptCount"]!.GetValue<int>());
        Assert.Equal(3, node.Ledger.EventsFor(id).OfType<JobRequeued>().Count());
        Assert.Contains("missing output", string.Join(" ", node.Agent.Runs.Last().Arguments));
    }

    [Fact]
    public async Task Missing_evidence_then_gap_then_descope_releases_the_next_step()
    {
        await using var node = await StartAsync();
        int evaluations = 0;
        node.Agent.Evaluate = request => ++evaluations switch {
            1 => "[]",
            2 => """[{"criterion":0,"outcome":"fix","evidence":"missing archive"}]""",
            3 => """[{"criterion":0,"outcome":"descope","evidence":"archive was destroyed and no backup exists"}]""",
            _ => """[{"criterion":0,"outcome":"pass","evidence":"verified"}]"""
        };
        var run = await node.RunAsync(Card(1), Card(2,1));
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromMinutes(12));
        var first = await node.JobAsync(run, 1);
        var detail = await node.GetAsync($"/api/jobs/{first.JobId}");
        Assert.Equal(1, first.AttemptCount); // "[]" is asked again and uses no attempt (L2-355)
        Assert.Contains("destroyed", detail["evaluation"]!.ToString());
        Assert.Contains("missing archive", string.Join(" ", node.Agent.Runs.ElementAt(1).Arguments));
        Assert.Equal(4, evaluations);
    }

    [Fact]
    public async Task Workflow_criteria_are_checked_after_both_branches_and_repair_only_integration()
    {
        await using var node = await StartAsync();
        var definition = Definition(Card(1), Card(2));
        definition["evaluation"] = new JsonArray("Check both totals");
        int reviews = 0;
        node.Agent.Evaluate = request => request.Environment!["TUTTI_CRITERIA_COUNT"] == "1"
            ? """[{"criterion":0,"outcome":"pass","evidence":"step verified"}]"""
            : ++reviews == 1
                ? """[{"criterion":0,"outcome":"pass","evidence":"outputs present"},{"criterion":1,"outcome":"fix","evidence":"totals differ"}]"""
                : """[{"criterion":0,"outcome":"pass","evidence":"outputs present"},{"criterion":1,"outcome":"pass","evidence":"totals agree"}]""";
        var id = await node.RunDefinitionAsync(definition);
        await node.UntilAsync(id, "Succeeded", TimeSpan.FromMinutes(1));
        var run = await node.RunDetailAsync(id);
        Assert.Equal("Done", run["lifecycle"]!.ToString());
        Assert.Contains("totals agree", run["evaluation"]!.ToString());
        Assert.Equal(4, node.Agent.Runs.Count);
        Assert.Equal(2, reviews);
    }

    [Fact]
    public async Task Reported_blocker_needs_a_reasoned_descope_after_repair()
    {
        await using var node = await StartAsync();
        node.Agent.Script = Answers("TUTTI_FAILED\nNo archive or surviving backup");
        node.Agent.Evaluate = _ => node.Agent.Evaluations.Count == 1
            ? """[{"criterion":0,"outcome":"pass","evidence":"Agent exited"}]"""
            : """[{"criterion":0,"outcome":"descope","evidence":"Confirmed permanent loss from backup log"}]""";
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { title = "Archive", prompt = "Restore deleted archive" });
        var created = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Working", created["lifecycle"]?.ToString());
        var id = created["jobId"]!.GetValue<Guid>();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)?.Status == JobStatus.Succeeded, TimeSpan.FromMinutes(12));
        var job = node.Ledger.GetJob(id)!;
        Assert.Equal(2, job.AttemptCount);
        Assert.Contains("permanent loss", job.Result!.Summary);
        Assert.Equal("descope", Assert.Single(job.Findings!).Outcome);
    }
}
