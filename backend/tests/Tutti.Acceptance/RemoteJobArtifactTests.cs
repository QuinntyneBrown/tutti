// Traces to: L2-096, L2-097, L2-046. The downloading node only has the replicated index.
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class RemoteJobArtifactTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Another_node_fetches_verified_file_blocks_and_reports_a_missing_producer(bool delayFirstBlock)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(time, seed: 96);
        var factory = new FactoryMembership(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));
        await using var a = new TestNode().OnNetwork(network, time, "owner").JoinFactory(factory);
        await using var b = new TestNode().OnNetwork(network, time, "worker").JoinFactory(factory);
        var owner = await a.CreateSessionClientAsync();
        var bytes = new byte[270_123];
        new Random(179).NextBytes(bytes);
        await b.InstallFakeAgentAsync();
        b.Services.GetRequiredService<FakeAgentRunner>().Script = (request, ct) =>
        {
            File.WriteAllBytes(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "demo.bin"), bytes);
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "empty.txt"), "");
            File.WriteAllBytes(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "reverse.bin"), bytes.Reverse().ToArray());
            return JobOutputTests.Writes("Completed report")(request, ct);
        };
        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        var peers = a.Services.GetRequiredService<PeerTable>();
        await TestNode.Eventually(() => peers.Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online), time);
        var submitted = await owner.PostAsJsonAsync("/api/jobs", JobOutputTests.Draft());
        var id = (await submitted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var store = a.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)?.Status == JobStatus.Succeeded, time);
        var root = $"/api/jobs/{id}/artifacts";
        var files = await owner.GetFromJsonAsync<JsonElement>(root);
        var file = files[0].GetProperty("files")[0];
        var path = $"{root}/{file.GetProperty("id").GetGuid()}";
        using (var db = a.Services.GetRequiredService<NodeDatabase>().Open())
            Assert.Equal(0L, NodeDatabase.Scalar(db, "SELECT COUNT(*) FROM job_artifacts"));

        async Task<HttpResponseMessage> Download()
        {
            var task = owner.GetAsync(path);
            await TestNode.Eventually(() => task.IsCompleted, time, 15_000);
            return await task;
        }
        var response = await Download();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(bytes, await response.Content.ReadAsByteArrayAsync());

        var empty = $"{root}/{files[0].GetProperty("files")[1].GetProperty("id").GetGuid()}";
        var reverse = $"{root}/{files[0].GetProperty("files")[2].GetProperty("id").GetGuid()}";
        // L2-097 AC6. Hold the first large reply past the next request's original slot.
        // The clock jump represents a slow producer without adding real-time sleeps.
        var delayed = 0;
        if (delayFirstBlock)
        {
            var codec = new EnvelopeCodec(MeshKey.Derive(factory.Secret));
            network.ObserveUnicast = data =>
            {
                if (Volatile.Read(ref delayed) == 0 &&
                    codec.Open(data.Span).Message is TransferChunk { Kind: TransferKind.ArtifactBlock, TotalLength: > 128_000 } &&
                    Interlocked.Exchange(ref delayed, 1) == 0)
                    time.Advance(TimeSpan.FromSeconds(1));
            };
        }
        var concurrent = Task.WhenAll(owner.GetByteArrayAsync(path), owner.GetByteArrayAsync(reverse), owner.GetByteArrayAsync(empty));
        await TestNode.Eventually(() => concurrent.IsCompleted, time, 20_000);
        var results = await concurrent;
        network.ObserveUnicast = null;
        Assert.Equal(delayFirstBlock ? 1 : 0, delayed);
        Assert.Equal(bytes, results[0]);
        Assert.Equal(bytes.Reverse(), results[1]);
        Assert.Empty(results[2]);
        Assert.Equal(0, a.Services.GetRequiredService<MeshMetrics>().RejectedCount(RejectionReasons.RateLimit));

        using (var db = b.Services.GetRequiredService<NodeDatabase>().Open())
            NodeDatabase.Execute(db, "UPDATE job_artifacts SET content = zeroblob(length(content))");
        var damaged = await Download();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, damaged.StatusCode);
        Assert.Null(damaged.Content.Headers.ContentDisposition);
        await b.KillAsync();
        await TestNode.Eventually(() => !peers.Snapshot().Any(p => p.Status is PeerStatus.Online or PeerStatus.Suspect), time);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Download()).StatusCode);
        Assert.Single((await owner.GetFromJsonAsync<JsonElement>(root)).EnumerateArray());
    }
}
