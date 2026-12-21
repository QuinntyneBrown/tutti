// Traces to: L2-096, L2-097. Multiple producers, including tasks, and owner-only run downloads.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    [Fact]
    public async Task Workflow_artifacts_belong_to_the_actual_job_including_generated_tasks()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var client = await JobArtifactTests.Client(node, owner, "Other");
        client.DefaultRequestHeaders.Add("Cookie", owner.DefaultRequestHeaders.GetValues("Cookie"));
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (request, ct) =>
        {
            var first = runner.Runs.Count == 1;
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "report.txt"), first ? "plan" : "data");
            return JobOutputTests.Writes(first ? Tasks(1).GetRawText() : "TUTTI_OK\nExported")(request, ct);
        };
        var run = await Start(owner, Request(Generator()));
        var url = $"{Url}/{run["id"]}/artifacts";
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        (await owner.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => runs.Recent().Single() is { Status: "Succeeded", Count: 2 },
            node.Services.GetRequiredService<FakeTimeProvider>());
        var groups = await owner.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(2, groups.GetArrayLength());
        var child = Batch(await ReadRun(owner, run))["tasks"]![0]!["jobId"]!.GetValue<Guid>();
        var other = await Start(owner, Request(Card(1)));
        foreach (var i in new[] { 0, 1 })
        {
            var id = groups[i].GetProperty("jobId").GetGuid();
            Assert.Equal(i == 0 ? JobId(run, 1) : child, id);
            var file = groups[i].GetProperty("files")[0];
            Assert.Equal("report.txt", file.GetProperty("name").GetString());
            var fid = file.GetProperty("id").GetGuid();
            var path = $"{url}/{id}/{fid}";
            Assert.Equal(i == 0 ? "plan" : "data", await owner.GetStringAsync(path));
            Assert.Equal(await owner.GetByteArrayAsync($"/api/jobs/{id}/artifacts/{fid}"), await owner.GetByteArrayAsync(path));
            Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Url}/{other["id"]}/artifacts/{id}/{fid}")).StatusCode);
            foreach (var endpoint in new[] { url, path })
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync(endpoint)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(endpoint)).StatusCode);
            }
        }
    }
}
