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
        Assert.Equal(2, first.AttemptCount);
        Assert.Contains("destroyed", detail["evaluation"]!.ToString());
        Assert.Contains("missing archive", string.Join(" ", node.Agent.Runs.ElementAt(2).Arguments));
        Assert.Equal(4, evaluations);
    }
}
