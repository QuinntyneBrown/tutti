// Traces to: L2-260, L2-020 AC1 (visible on every online peer within 1 s), L2-033 AC1 (a peer's change), L2-018 AC1 (peers receive it)
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Jobs;
using Tutti.Node.Mesh;
using Tutti.Node.Output;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class LedgerReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public LedgerReplicationTests() => _network = new SimulatedNetwork(_time, seed: 44);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name)
    {
        var node = new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio);
        _nodes.Add(node);
        return node;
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

    /// <summary>Three members that see each other online.</summary>
    private async Task<TestNode[]> FactoryOfThreeAsync()
    {
        var nodes = new[] { Node("a"), Node("b"), Node("c") };
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 2));
        return nodes;
    }

    private static async Task<Guid> SubmitAsync(TestNode node, string prompt)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Replicate me",
            ["prompt"] = prompt,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    // L2-017 AC5: A hears B, but B hears only direct replies from A.
    [Fact]
    public async Task One_way_group_loss_does_not_delay_creation_or_dependency_release()
    {
        _network.DropMulticastWhen = (from, to) => from == "a" && to == "b";
        var nodes = await FactoryOfThreeAsync();
        var ledger = nodes[0].Services.GetRequiredService<LocalLedger>();
        var b = nodes[1];
        var parent = Guid.NewGuid();
        var child = Guid.NewGuid();
        var draft = new JobDraft { Title = "Work", Prompt = "Go" };
        var start = _time.GetUtcNow();
        ledger.Record(new JobCreated { JobId = parent, Draft = draft });
        ledger.Record(new JobCreated { JobId = child, Draft = draft with { Title = "Child", Prompt = "Finish work", DependsOn = [parent] } });
        await Drive(() => JobOn(b, child)?.Status == JobStatus.Blocked);
        Assert.True(_time.GetUtcNow() - start <= TimeSpan.FromSeconds(1), "Creation waited for historical repair");
        start = _time.GetUtcNow();
        ledger.Record(new JobClaimed { JobId = parent, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = parent, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded });
        await Drive(() => JobOn(b, child)?.Status == JobStatus.Queued);
        Assert.True(_time.GetUtcNow() - start <= TimeSpan.FromSeconds(1), "Release waited for historical repair");
        await Drive(() => JobOn(nodes[2], child)?.Status == JobStatus.Queued);
        foreach (var node in nodes)
            Assert.Single(node.Services.GetRequiredService<LedgerStore>().EventsFor(parent).OfType<JobCompleted>());
    }

    // L2-260: even an idle peer must never learn about the job or its history.
    [Fact]
    public async Task Local_only_work_stays_private_through_execution_repair_and_compaction()
    {
        var nodes = await FactoryOfThreeAsync();
        var a = nodes[0];
        var b = nodes[1];
        var store = a.Services.GetRequiredService<LedgerStore>();
        var origin = a.Services.GetRequiredService<LocalLedger>().NodeId;
        var client = await a.CreateSessionClientAsync();
        var prompt = new string('x', 12_000);
        var shared = await SubmitAsync(a, prompt);
        var body = new { title = "Private", prompt, localOnly = true };
        var invalid = await client.PostAsJsonAsync("/api/jobs", new { title = "Invalid", prompt, localOnly = "true" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var reply = await client.PostAsJsonAsync("/api/jobs", body);
        Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
        var id = (await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.NotEqual(shared, id);
        Assert.Equal(JobStatus.Queued, JobOn(a, id)!.Status);
        Assert.Equal(id, (await (await client.PostAsJsonAsync("/api/jobs", body)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid());
        var blocked = await client.PostAsJsonAsync("/api/jobs", new { title = "Leak", prompt, dependsOn = new[] { id } });
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        await Drive(() => JobOn(b, shared) != null);
        Assert.Null(JobOn(b, id));
        await client.PostAsync($"/api/jobs/{shared}/cancel", null);
        var last = store.MaxSequence(origin);
        var definition = new { title = "Private run", localOnly = true,
            cards = new[] { new { id = 1, title = "Review", prompt, after = Array.Empty<int>() } } };
        var preview = await client.PostAsJsonAsync("/api/diagnostics/preview", definition);
        var matrix = (await preview.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cards")[0].GetProperty("matrix");
        Assert.Equal(origin, Assert.Single(matrix.EnumerateArray()).GetProperty("id").GetGuid());

        await a.InstallFakeAgentAsync();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        a.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, token) =>
        {
            await write("Private line");
            await release.Task.WaitAsync(token);
            return new AgentRunResult(0, false);
        };
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        try
        {
            await Drive(() => JobOn(a, id)?.Status == JobStatus.Running);
            Assert.Equal(origin, JobOn(a, id)!.Node);
            var announce = a.Services.GetRequiredService<LocalAnnouncement>().Build(new(IPAddress.Loopback, 7123));
            Assert.DoesNotContain(id, announce.RunningJobs);
            var gate = a.Services.GetRequiredService<RemoteEventGate>();
            var forged = new JobCancelRequested { Origin = Guid.NewGuid(), Sequence = 1, Timestamp = 1, JobId = id };
            Assert.Equal(1, gate.Admit([forged]).Rejected);
            var dependent = new JobCreated
            {
                Origin = forged.Origin, Sequence = 2, Timestamp = 2, JobId = Guid.NewGuid(),
                Draft = new() { Title = "Read result", Prompt = "Repeat the dependency summary", DependsOn = [id] },
            };
            Assert.Equal(1, gate.Admit([dependent]).Rejected);
        }
        finally { release.TrySetResult(); }
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Succeeded);
        Assert.Equal(last, store.MaxSequence(origin));
        Assert.True(store.Compact(id));
        var after = await SubmitAsync(a, "Visible after private work");
        await Drive(() => JobOn(b, after) != null);
        Assert.DoesNotContain(store.Range(origin, long.MinValue, long.MaxValue, 100), e => e.JobId == id);
        Assert.Equal(store.MaxSequence(origin), store.Digest().Single(d => d.Origin == origin).Sequence);
        Assert.All(nodes.Skip(1), n => Assert.Empty(n.Services.GetRequiredService<LedgerStore>().EventsFor(id)));
    }

    // L2-260 AC4: knowing both IDs is insufficient to retrieve local files or subscribe to the log.
    [Fact]
    public async Task Local_only_output_and_artifacts_are_unavailable_even_by_direct_peer_request()
    {
        var nodes = await FactoryOfThreeAsync();
        var producer = nodes[0];
        var peer = nodes[1];
        var owner = await producer.CreateSessionClientAsync();
        var origin = producer.Services.GetRequiredService<LocalLedger>().NodeId;
        var target = peer.Services.GetRequiredService<PeerTable>().Snapshot().Single(p => p.NodeId == origin);
        var address = new IPEndPoint(IPAddress.Parse(target.Address), target.Port);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await producer.InstallFakeAgentAsync();
        producer.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (request, write, token) =>
        {
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "report.txt"), "local file");
            await write("private output");
            await release.Task.WaitAsync(token);
            return new AgentRunResult(0, false);
        };
        (await owner.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        var reply = await owner.PostAsJsonAsync("/api/jobs", new { title = "Report", prompt = "Write a report", localOnly = true });
        var id = (await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        try
        {
            await Drive(() => producer.Services.GetRequiredService<Tutti.Node.Worker.OutputLog>().Read(id).Count == 1);
            using var subscription = await Drive(peer.Services.GetRequiredService<RemoteOutputClient>()
                .OpenAsync(origin, address, id, CancellationToken.None));
            Assert.NotNull(subscription);
            Assert.Equal(0, producer.Services.GetRequiredService<RemoteOutputPublisher>().ActiveSubscriptions);
        }
        finally { release.TrySetResult(); }
        await Drive(() => JobOn(producer, id)?.Status == JobStatus.Succeeded);
        var file = Assert.Single(JobOn(producer, id)!.Result!.Artifacts!);
        Assert.Equal("local file", await owner.GetStringAsync($"/api/jobs/{id}/artifacts/{file.Id}"));
        var transfers = peer.Services.GetRequiredService<MeshSession>().Current!.Transfers;
        var received = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        transfers.Completed += transfer =>
        {
            if (transfer.Kind == TransferKind.ArtifactBlock) received.TrySetResult(transfer.Payload);
            return ValueTask.CompletedTask;
        };
        var nonce = Guid.NewGuid().ToByteArray();
        byte[] request = [.. nonce, .. id.ToByteArray(), .. file.Id.ToByteArray(), 0, 0, 0, 0];
        await Drive(transfers.SendAsync(origin, address, TransferKind.ArtifactRequest, request, CancellationToken.None));
        var block = await Drive(received.Task);
        Assert.Equal<byte>([.. nonce, 0], block);
        Assert.Empty(producer.Services.GetRequiredService<LedgerStore>().Digest());
    }

    // L2-020 AC1: a job created on one node is visible on every online peer within 1 s.
    [Fact]
    public async Task A_new_job_is_visible_on_every_online_peer_within_one_second()
    {
        var (a, b, c) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;

        var posted = _time.GetUtcNow();
        var id = await SubmitAsync(a, $"Replicate {Guid.NewGuid()}");
        await _time.DriveSettled(() => JobOn(b, id) is not null && JobOn(c, id) is not null);

        Assert.True(_time.GetUtcNow() - posted < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - posted).TotalMilliseconds} ms of node time");
        foreach (var peer in new[] { b, c })
        {
            var job = JobOn(peer, id)!;
            Assert.Equal(JobStatus.Queued, job.Status);
            Assert.Equal("Replicate me", job.Draft.Title);
            Assert.Equal(a.Services.GetRequiredService<LocalLedger>().NodeId, job.CreatedBy);
        }
    }

    // L2-015 with L2-020 AC1: an event too large for one datagram travels as a chunked transfer.
    [Fact]
    public async Task A_job_with_a_large_prompt_replicates_as_a_transfer()
    {
        var (a, b, c) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;
        var prompt = string.Concat(Enumerable.Repeat("Large prompt line. ", 3000)); // ~57 KB

        var posted = _time.GetUtcNow();
        var id = await SubmitAsync(a, prompt);
        await _time.DriveSettled(() => JobOn(b, id) is not null && JobOn(c, id) is not null);

        Assert.True(_time.GetUtcNow() - posted < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - posted).TotalMilliseconds} ms of node time");
        Assert.Equal(prompt, JobOn(b, id)!.Draft.Prompt);
        Assert.Equal(prompt, JobOn(c, id)!.Draft.Prompt);
    }

    private static async Task AcceptJobsAsync(TestNode node)
    {
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
    }

    // Later events of a job replicate too, so every node computes the same state (L2-016), and the claim
    // protocol (050) lets exactly one of the accepting nodes run it.
    [Fact]
    public async Task A_run_on_one_node_is_seen_by_its_peers_and_not_repeated()
    {
        var (a, b, c) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;
        await AcceptJobsAsync(a);
        await AcceptJobsAsync(b);

        var id = await SubmitAsync(a, $"Run me {Guid.NewGuid()}");
        await Drive(() => JobOn(a, id)?.Status.IsTerminal() == true && JobOn(b, id)?.Status.IsTerminal() == true);
        var runner = new[] { a, b }.Single(n => n.Services.GetRequiredService<FakeAgentRunner>().Runs.Count == 1);
        var final = JobOn(runner, id)!;
        static (JobStatus, Guid?, long) View(JobState? j) => j is null ? default : (j.Status, j.Node, j.UpdatedTimestamp);
        await Drive(() => View(JobOn(b, id)) == View(final) && View(JobOn(c, id)) == View(final));

        Assert.Equal(runner.Services.GetRequiredService<LocalLedger>().NodeId, final.Node);
        Assert.Equal(1, a.Services.GetRequiredService<FakeAgentRunner>().Runs.Count + b.Services.GetRequiredService<FakeAgentRunner>().Runs.Count);
        Assert.Equal(JobStatus.Succeeded, final.Status);
        Assert.Equal(
            a.Services.GetRequiredService<LedgerStore>().EventsFor(id).Select(e => (e.Origin, e.Sequence)),
            b.Services.GetRequiredService<LedgerStore>().EventsFor(id).Select(e => (e.Origin, e.Sequence)));
    }

    // L2-033 AC1: a UI connected to this node hears of a job created on a peer within 1 s.
    [Fact]
    public async Task A_peers_new_job_is_announced_on_the_local_event_stream()
    {
        var (a, b, _) = await FactoryOfThreeAsync() is var n ? (n[0], n[1], n[2]) : default;
        var client = await b.CreateSessionClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/events");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        using var events = new SseReader(await response.Content.ReadAsStreamAsync());
        Assert.Equal("ready", (await events.NextAsync()).Name);

        var posted = _time.GetUtcNow();
        var id = await SubmitAsync(a, $"Announce me {Guid.NewGuid()}");
        while (true)
        {
            var (name, data) = await _time.DriveSettled(events.NextAsync(timeoutMs: 20_000));
            if (name != "data-changed") continue;
            var scopes = JsonDocument.Parse(data).RootElement.GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).ToArray();
            if (!scopes.Contains($"job:{id}")) continue;
            Assert.Contains("jobs", scopes);
            break;
        }
        Assert.True(_time.GetUtcNow() - posted < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - posted).TotalMilliseconds} ms of node time");
    }
}
