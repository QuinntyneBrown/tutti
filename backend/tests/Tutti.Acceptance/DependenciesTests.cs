// Traces to: L2-255 AC2–4, L2-032 AC1-AC4 (job dependencies)
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class DependenciesTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public DependenciesTests() => _network = new SimulatedNetwork(_time, seed: 59);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 20, int maxMs = 30_000)
    {
        var moved = 0;
        while (!task.IsCompleted)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
        return await task;
    }

    private Task Drive(Func<bool> condition) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }));

    /// <summary>a submits, b runs (each run waits until the test sets its exit code), c watches.</summary>
    private async Task<(TestNode A, TestNode B, TestNode C, Func<string, int, bool> Finish)> FactoryAsync()
    {
        var nodes = new[] { "a", "b", "c" }.Select(name =>
        {
            var node = new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio);
            _nodes.Add(node);
            return node;
        }).ToArray();
        var exits = new System.Collections.Concurrent.ConcurrentDictionary<string, TaskCompletionSource<int>>();
        TaskCompletionSource<int> Exit(string title) => exits.GetOrAdd(title, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));
        var b = nodes[1];
        b.Services.GetRequiredService<FakeAgentRunner>().Script = async (request, ct) =>
        {
            var title = string.Join(" ", request.Arguments); // the preamble's first line quotes the job's own title
            var name = new[] { "Design", "Implement", "Review" }.First(t => title.Contains($": \"{t}\")"));
            var code = await Exit(name).Task.WaitAsync(ct);
            return ([$"{name} done"], new AgentRunResult(code, false));
        };
        await b.InstallFakeAgentAsync();
        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true, ["slots"] = 3 }))
            .EnsureSuccessStatusCode();
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 2));
        return (nodes[0], b, nodes[2], (title, code) => Exit(title).TrySetResult(code));
    }

    private static async Task<HttpResponseMessage> PostAsync(TestNode node, string title, Guid[]? dependsOn = null, string? dedupKey = null)
    {
        var body = new JsonObject { ["kind"] = "implement", ["title"] = title, ["prompt"] = $"{title} {Guid.NewGuid()}", ["maxAttempts"] = 1 };
        if (dependsOn is not null) body["dependsOn"] = new JsonArray([.. dependsOn.Select(d => (JsonNode)d.ToString())]);
        if (dedupKey is not null) body["dedupKey"] = dedupKey;
        return await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", body);
    }

    private static async Task<Guid> SubmitAsync(TestNode node, string title, params Guid[] dependsOn)
    {
        var response = await PostAsync(node, title, dependsOn.Length > 0 ? dependsOn : null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    [Theory]
    [InlineData(0, "success", true)]
    [InlineData(1, "failure", true)]
    [InlineData(1, "either", true)]
    [InlineData(0, "either", true)]
    [InlineData(0, "failure", false)]
    [InlineData(1, "success", false)]
    public async Task Follow_up_observes_the_source_outcome_on_every_peer(int exit, string trigger, bool runs)
    {
        var (a, b, c, finish) = await FactoryAsync();
        var source = await SubmitAsync(a, "Design");
        var client = await a.CreateSessionClientAsync();
        async Task<Guid> Follow(string title)
        {
            var response = await client.PostAsJsonAsync("/api/jobs", new
            {
                kind = "custom", title, prompt = title, dependsOn = new[] { source }, dependencyTrigger = trigger
            });
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        }
        var child = await Follow("Implement");
        await Drive(() => JobOn(b, source)?.Status == JobStatus.Running && JobOn(c, child)?.Status == JobStatus.Blocked);
        finish("Design", exit);
        var expected = runs ? JobStatus.Running : JobStatus.Cancelled;
        await Drive(() => new[] { a, b, c }.All(n => JobOn(n, child)?.Status == expected));
        var late = await Follow("Review");
        await Drive(() => JobOn(c, late)?.Status == expected);
        if (runs)
        {
            finish("Implement", 0);
            finish("Review", 0);
            await Drive(() => JobOn(a, late)?.Status == JobStatus.Succeeded);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Separate_success_and_failure_follow_ups_release_only_the_matching_job(int exit)
    {
        var (a, b, c, finish) = await FactoryAsync();
        var source = await SubmitAsync(a, "Design");
        var client = await a.CreateSessionClientAsync();
        async Task<Guid> Create(string title, string trigger)
        {
            var response = await client.PostAsJsonAsync("/api/jobs", new
            {
                title, kind = "test", prompt = "Handle the outcome", dependsOn = new[] { source }, dependencyTrigger = trigger
            });
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        }
        var success = await Create("Implement", "success");
        var failure = await Create("Review", "failure");
        Assert.NotEqual(success, failure);
        await Drive(() => JobOn(b, source)?.Status == JobStatus.Running &&
            JobOn(c, success)?.Status == JobStatus.Blocked && JobOn(c, failure)?.Status == JobStatus.Blocked);
        finish("Design", exit);
        var (match, skip) = exit == 0 ? (success, failure) : (failure, success);
        await Drive(() => new[] { a, b, c }.All(n =>
            JobOn(n, match)?.Status == JobStatus.Running && JobOn(n, skip)?.Status == JobStatus.Cancelled));
        finish(exit == 0 ? "Implement" : "Review", 0);
        await Drive(() => JobOn(a, match)?.Status == JobStatus.Succeeded);
        Assert.Equal(2, b.Services.GetRequiredService<FakeAgentRunner>().Runs.Count);
    }

    [Fact]
    public async Task Follow_up_requires_one_source_and_a_known_trigger()
    {
        var a = new TestNode();
        _nodes.Add(a);
        var source = await SubmitAsync(a, "Design");
        var client = await a.CreateSessionClientAsync();
        async Task<HttpStatusCode> Post(string trigger, params Guid[] ids) =>
            (await client.PostAsJsonAsync("/api/jobs", new { title = "Review", kind = "test", prompt = "Review",
                dependsOn = ids, dependencyTrigger = trigger })).StatusCode;
        Assert.Equal(HttpStatusCode.BadRequest, await Post("sometimes", source));
        Assert.Equal(HttpStatusCode.BadRequest, await Post("either"));
        Assert.Equal(HttpStatusCode.BadRequest, await Post("either", Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.BadRequest, await Post("failure", source, source));
        var ids = new HashSet<Guid>();
        foreach (var trigger in new[] { "either", "failure" })
        {
            var response = await client.PostAsJsonAsync("/api/jobs", new { title = "Review", kind = "test",
                prompt = "Review", dependsOn = new[] { source }, dependencyTrigger = trigger });
            response.EnsureSuccessStatusCode();
            ids.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid());
        }
        Assert.Equal(2, ids.Count);
        (await client.PostAsync($"/api/jobs/{source}/cancel", null)).EnsureSuccessStatusCode();
        Assert.All(ids, id => Assert.Equal(JobStatus.Cancelled, JobOn(a, id)!.Status));
    }

    // L2-032 AC1: B waits Blocked, and is queued within 1 s on every node when A succeeds.
    [Fact]
    public async Task A_job_is_queued_on_every_node_when_its_dependency_succeeds()
    {
        var (a, b, c, finish) = await FactoryAsync();
        var design = await SubmitAsync(a, "Design");
        var implement = await SubmitAsync(a, "Implement", design);
        await Drive(() => JobOn(b, design)?.Status == JobStatus.Running && JobOn(c, implement) is not null);
        Assert.All(new[] { a, b, c }, n => Assert.Equal(JobStatus.Blocked, JobOn(n, implement)!.Status));

        finish("Design", 0);
        await Drive(() => JobOn(a, design)?.Status == JobStatus.Succeeded);
        var done = _time.GetUtcNow();
        await _time.DriveSettled(() => new[] { a, b, c }.All(n => JobOn(n, implement)?.Status is JobStatus.Queued or JobStatus.Running));
        Assert.True(_time.GetUtcNow() - done < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - done).TotalMilliseconds} ms of node time");

        await Drive(() => JobOn(c, implement)?.Status == JobStatus.Running); // and it runs
        finish("Implement", 0);
        await Drive(() => JobOn(c, implement)?.Status == JobStatus.Succeeded);
    }

    // L2-032 AC2: when A fails, B is cancelled with dependency-failed: <A id>, and so is what waits on B.
    [Fact]
    public async Task A_failed_dependency_cancels_the_jobs_that_wait_on_it()
    {
        var (a, b, c, finish) = await FactoryAsync();
        var design = await SubmitAsync(a, "Design");
        var implement = await SubmitAsync(a, "Implement", design);
        var review = await SubmitAsync(a, "Review", implement);
        await Drive(() => JobOn(b, design)?.Status == JobStatus.Running && JobOn(c, review) is not null);

        finish("Design", 1);
        await Drive(() => new[] { a, b, c }.All(n => JobOn(n, review)?.Status == JobStatus.Cancelled));

        foreach (var node in new[] { a, b, c })
        {
            Assert.Equal(JobStatus.Failed, JobOn(node, design)!.Status);
            Assert.Equal(JobStatus.Cancelled, JobOn(node, implement)!.Status);
            Assert.Equal($"dependency-failed: {design}", JobOn(node, implement)!.Reason);
            Assert.Equal($"dependency-failed: {implement}", JobOn(node, review)!.Reason);
        }
        Assert.Single(b.Services.GetRequiredService<FakeAgentRunner>().Runs);
    }

    // L2-032 AC2 with L2-027: cancelling a job cancels the jobs that wait on it.
    [Fact]
    public async Task Cancelling_a_dependency_cancels_the_jobs_that_wait_on_it()
    {
        var a = new TestNode();
        _nodes.Add(a);
        var design = await SubmitAsync(a, "Design");
        var implement = await SubmitAsync(a, "Implement", design);

        (await (await a.CreateSessionClientAsync()).PostAsync($"/api/jobs/{design}/cancel", null)).EnsureSuccessStatusCode();

        Assert.Equal(JobStatus.Cancelled, JobOn(a, implement)!.Status);
        Assert.Equal($"dependency-failed: {design}", JobOn(a, implement)!.Reason);
    }

    // L2-032 AC3: an unknown dependency is refused.
    [Fact]
    public async Task An_unknown_dependency_is_refused()
    {
        var a = new TestNode();
        _nodes.Add(a);
        var unknown = Guid.NewGuid();

        var response = await PostAsync(a, "Implement", [unknown]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("unknown-dependency", problem.GetProperty("code").GetString());
        Assert.Equal($"There is no job {unknown}.", problem.GetProperty("errors").GetProperty("dependsOn")[0].GetString());
    }

    // L2-032 AC4: a draft that would make a job wait on itself is refused. With deduplication (L2-021) a draft can
    // name an existing active job, so depending on that job, directly or through others, would be a cycle.
    [Fact]
    public async Task A_dependency_cycle_is_refused()
    {
        var a = new TestNode();
        _nodes.Add(a);
        var first = await PostAsync(a, "Design", dedupKey: "csv-export");
        var design = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var implement = await SubmitAsync(a, "Implement", design);

        var direct = await PostAsync(a, "Design again", [design], dedupKey: "csv-export");
        var through = await PostAsync(a, "Design again", [implement], dedupKey: "csv-export");

        foreach (var response in new[] { direct, through })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("dependency-cycle", problem.GetProperty("code").GetString());
        }
    }
}
