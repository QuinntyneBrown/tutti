// Traces to: L2-046
using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class PeerInputHardeningTests : IDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
    private readonly SimulatedNetwork _network;
    private readonly CancellationTokenSource _stop = new();
    private readonly EnvelopeCodec _codec = new(MeshKey.Derive(RandomNumberGenerator.GetBytes(32)));
    private readonly Guid _factory = Guid.NewGuid();

    public PeerInputHardeningTests() => _network = new SimulatedNetwork(_time, seed: 46);

    public void Dispose() => _stop.Cancel();

    private static NodeDatabase NewDatabase()
    {
        var database = new NodeDatabase(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-hard-").FullName));
        database.Initialize();
        return database;
    }

    private MeshSender NewSender(Guid? id = null) =>
        new(_codec, new SequenceCounter(NewDatabase()), new LedgerClock(_time), _factory, id ?? Guid.NewGuid());

    private TransferService NewTransfers(IMeshTransport transport, MeshMetrics metrics)
    {
        var sender = NewSender();
        return new TransferService(sender, transport, new ReliableMessenger(sender, transport, new SequenceCounter(NewDatabase()), _time), _time, metrics);
    }

    // L2-046 AC2: a peer sending 1000 datagrams in a second gets at most 200 processed, and the rest are counted.
    [Fact]
    public async Task A_flooding_peer_is_limited_to_200_datagrams_a_second()
    {
        var flooder = _network.Join("flooder");
        var calm = _network.Join("calm");
        var receiver = _network.Join("receiver");
        var metrics = new MeshMetrics();
        var handled = new Dictionary<IPEndPoint, int>();
        int Count(IMeshTransport t) { lock (handled) return handled.GetValueOrDefault(t.LocalEndpoint); }
        var inbox = new MeshInbox(_codec, metrics, new ReplayGuard(_time), new LedgerClock(_time), new PeerRateLimiter(_time));
        _ = inbox.RunAsync(receiver, m => { lock (handled) handled[m.From] = handled.GetValueOrDefault(m.From) + 1; return ValueTask.CompletedTask; }, _stop.Token);
        var sender = NewSender();
        ulong seq = 0;

        for (var second = 1; second <= 2; second++)
        {
            for (var i = 0; i < 1000; i++) await flooder.SendMulticastAsync(sender.Seal(new Ack(++seq)));
            await calm.SendMulticastAsync(NewSender().Seal(new Leave()));
            await Support.TestNode.Eventually(() => Count(calm) == second);

            Assert.Equal(200 * second, Count(flooder));
            Assert.Equal(800 * second, metrics.RejectedCount(RejectionReasons.RateLimit));
            _time.Advance(TimeSpan.FromSeconds(1)); // the bucket refills to 200, no more
        }
    }

    // L2-096. A peer's file index must be safe for display and retrieval, including after compaction.
    [Fact]
    public void Invalid_artifact_indexes_are_rejected_in_both_results_and_snapshots()
    {
        // Exercise the original 32 MiB policy explicitly, plus the current L2-096 defaults.
        var store = new LedgerStore(NewDatabase());
        var limits = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Tutti:Artifacts:MaxTotalBytes"] = (32L << 20).ToString() }).Build();
        var gate = new RemoteEventGate(store, new MeshMetrics(), NullLogger<RemoteEventGate>.Instance, limits);
        var defaults = new RemoteEventGate(store, new MeshMetrics(), NullLogger<RemoteEventGate>.Instance);
        var file = ArtifactInfo.Describe(Guid.NewGuid(), "results.csv", [1, 2]);
        var done = new JobCompleted { JobId = Guid.NewGuid(), Origin = Guid.NewGuid(), Sequence = 1, Timestamp = 1, Artifacts = [file] };
        var state = new JobState
        {
            JobId = done.JobId, Status = JobStatus.Succeeded,
            Draft = new JobDraft { Title = "Check", Prompt = "Run tests" },
        };
        JobSnapshot Snapshot(ArtifactInfo[] files) => new()
        {
            JobId = done.JobId, Origin = done.Origin, Sequence = 2, Timestamp = 2,
            State = state with { Result = new JobResult(null, 0, null, null, Artifacts: files) },
        };
        Assert.Null(gate.Check(done));
        Assert.Null(gate.Check(Snapshot([file])));
        var full = file with { Size = 1 << 30 };
        var second = full with { Id = Guid.NewGuid(), Name = "second.csv" };
        var third = file with { Id = Guid.NewGuid(), Name = "third.csv" };
        Assert.Null(defaults.Check(done with { Artifacts = [full, second] }));
        Assert.Null(defaults.Check(Snapshot([full, second])));
        Assert.NotNull(defaults.Check(done with { Artifacts = [full with { Size = full.Size + 1 }] }));
        Assert.NotNull(defaults.Check(Snapshot([full, second, third])));
        Assert.NotNull(defaults.Check(done with { Artifacts = [full, second, third] }));
        ArtifactInfo[][] invalid =
        [
            [null!], [file with { Id = Guid.Empty }], [file with { Name = "../private" }],
            [file with { Name = null! }], [file with { Name = "a\u202e.exe" }], [file with { Name = "con.txt" }],
            [file with { Size = -1 }], [file with { Size = int.MaxValue }], [file with { Sha256 = new string('x', 64) }],
            [file, file with { Name = "other.csv" }], [file, file with { Id = Guid.NewGuid(), Name = "RESULTS.CSV" }],
            Enumerable.Range(0, 33).Select(i => file with { Id = Guid.NewGuid(), Name = $"file{i}" }).ToArray(),
            Enumerable.Range(0, 3).Select(i => file with { Id = Guid.NewGuid(), Name = $"file{i}", Size = 16 * 1024 * 1024 }).ToArray(),
        ];
        foreach (var files in invalid)
        {
            Assert.NotNull(gate.Check(done with { Artifacts = files }));
            Assert.NotNull(gate.Check(Snapshot(files)));
        }
    }

    // L2-046 AC4: the public wire format and a typed workflow event have different trust boundaries.
    [Fact]
    public void Workflow_inputs_repair_an_interior_gap_without_allowing_arbitrary_sources()
    {
        var store = new LedgerStore(NewDatabase());
        var gate = new RemoteEventGate(store, new MeshMetrics(), NullLogger<RemoteEventGate>.Instance);
        var origin = Guid.NewGuid();
        var parent = Guid.NewGuid();
        var id = Guid.NewGuid();
        var draft = new JobDraft { Title = "Audit", Prompt = "Read the pinned file", DependsOn = [parent],
            RequiredCapabilities = ["input:files"], InputsFrom = [parent], ModelTier = "balanced" };
        var stamp = HybridTimestamp.Pack(1_766_000_000_000, 0);
        var created = new JobCreated { JobId = id, Origin = origin, Sequence = 2, Timestamp = stamp + 2, Draft = draft };
        var first = created with { JobId = parent, Sequence = 1, Timestamp = stamp,
            Draft = new JobDraft { Title = "Inventory", Prompt = "Publish the file" } };
        var tail = new JobClaimIntent { JobId = id, Origin = origin, Sequence = 3, Timestamp = stamp + 3, Node = origin };
        Assert.Equal(new AdmitResult(2, 0), gate.Admit([first, tail]));
        Assert.Equal(1, Assert.Single(store.Digest()).Sequence);
        Assert.Null(gate.Check(created));
        Assert.Equal(new AdmitResult(1, 0), gate.Admit([created]));
        Assert.Equal(new AdmitResult(0, 0), gate.Admit([created]));
        Assert.Equal(3, Assert.Single(store.Digest()).Sequence);
        Assert.Equal(parent, Assert.Single(store.GetJob(id)!.Draft.InputsFrom!));
        Assert.False(JobDraftParser.Parse(System.Text.Json.JsonSerializer.SerializeToElement(draft, LedgerJson.Options)).IsValid);
        var snapshot = new JobSnapshot { JobId = id, Origin = origin, Sequence = 2, Timestamp = stamp + 2,
            State = store.GetJob(id)! with { Status = JobStatus.Succeeded } };
        Assert.Null(gate.Check(snapshot));
        foreach (var invalid in new[] { draft with { InputsFrom = [Guid.NewGuid()] }, draft with { InputsFrom = [] },
            draft with { InputsFrom = [parent, parent] }, draft with { RequiredCapabilities = [] },
            draft with { InputsFrom = [id], DependsOn = [id] }, draft with { InputsFrom = [Guid.Empty], DependsOn = [Guid.Empty] },
            draft with { InputsFrom = Enumerable.Repeat(parent, 33).ToArray() }, draft with { Prompt = new string('x', 70000) } })
        {
            Assert.NotNull(gate.Check(created with { Draft = invalid }));
            Assert.NotNull(gate.Check(snapshot with { State = snapshot.State with { Draft = invalid } }));
        }
    }

    // L2-046 AC3: a JobCreated from a peer with a 70,000-character prompt is rejected and not stored.
    [Fact]
    public void A_peer_job_with_an_oversized_prompt_is_rejected_and_not_stored()
    {
        var store = new LedgerStore(NewDatabase());
        var metrics = new MeshMetrics();
        var gate = new RemoteEventGate(store, metrics, NullLogger<RemoteEventGate>.Instance);
        var origin = Guid.NewGuid();
        JobCreated Job(long seq, string prompt) => new()
        {
            JobId = Guid.NewGuid(), Origin = origin, Sequence = seq, Timestamp = HybridTimestamp.Pack(1_766_000_000_000, 0),
            Draft = new JobDraft { Title = "From a peer", Prompt = prompt },
        };
        var oversized = Job(1, new string('x', 70_000));
        var fine = Job(2, "Fix the bug");

        var result = gate.Admit([oversized, fine]);

        Assert.Equal(new AdmitResult(1, 1), result);
        Assert.Null(store.GetJob(oversized.JobId));
        Assert.NotNull(store.GetJob(fine.JobId));
        Assert.Equal(1, metrics.RejectedCount(RemoteEventGate.InvalidEvent));
        Assert.Contains("prompt", gate.Check(oversized));
    }

    // L2-046: a peer event must pass the same checks as a local one.
    [Fact]
    public void Peer_events_with_bad_identity_or_draft_fields_are_rejected()
    {
        var gate = new RemoteEventGate(new LedgerStore(NewDatabase()), new MeshMetrics(), NullLogger<RemoteEventGate>.Instance);
        var good = new JobCreated
        {
            JobId = Guid.NewGuid(), Origin = Guid.NewGuid(), Sequence = 1, Timestamp = 1,
            Draft = new JobDraft { Title = "Ok", Prompt = "Ok" },
        };
        Assert.Null(gate.Check(good));
        Assert.NotNull(gate.Check(good with { Sequence = 0 }));
        Assert.NotNull(gate.Check(good with { Origin = Guid.Empty }));
        Assert.NotNull(gate.Check(good with { JobId = Guid.Empty }));
        Assert.NotNull(gate.Check(good with { Timestamp = 0 }));
        Assert.NotNull(gate.Check(good with { Draft = good.Draft with { Title = "" } }));
        Assert.NotNull(gate.Check(good with { Draft = good.Draft with { Title = new string('t', 201) } }));
        Assert.NotNull(gate.Check(good with { Draft = good.Draft with { Priority = (JobPriority)99 } }));
        Assert.NotNull(gate.Check(good with { Draft = good.Draft with { MaxAttempts = 9 } }));
        Assert.NotNull(gate.Check(good with { Draft = good.Draft with { RequiredCapabilities = ["NOT VALID"] } }));
        Assert.NotNull(gate.Check(good with { Draft = good.Draft with { Repository = new JobRepository("file:///etc/passwd", null) } }));
    }

    // L2-046: a handler that throws is logged, and the receive loop goes on.
    [Fact]
    public async Task A_throwing_handler_does_not_stop_the_receive_loop()
    {
        var peer = _network.Join("peer");
        var receiver = _network.Join("receiver");
        var handled = 0;
        var second = new TaskCompletionSource();
        _ = new MeshInbox(_codec, new MeshMetrics(), logger: NullLogger.Instance).RunAsync(receiver, _ =>
        {
            if (Interlocked.Increment(ref handled) == 1) throw new InvalidOperationException("boom");
            second.TrySetResult();
            return ValueTask.CompletedTask;
        }, _stop.Token);

        var sender = NewSender();
        await peer.SendMulticastAsync(sender.Seal(new Leave()));
        await peer.SendMulticastAsync(sender.Seal(new Leave()));
        await second.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, handled);
    }

    // L2-046: incoming transfers hold only arrived chunks, at most 8 open per peer and 16 MiB declared in all.
    [Fact]
    public async Task Incoming_transfers_are_capped_per_peer_and_in_total()
    {
        var metrics = new MeshMetrics();
        var transfers = NewTransfers(_network.Join("receiver"), metrics);
        var from = new IPEndPoint(IPAddress.Parse("10.77.0.50"), 47701);

        async Task<bool> Open(Guid peer, int declared)
        {
            var before = transfers.ActiveIncoming;
            var chunk = new TransferChunk(Guid.NewGuid(), TransferKind.Output, declared, (declared + 999) / 1000, RandomNumberGenerator.GetBytes(32), 0, new byte[1000]);
            await transfers.HandleAsync(new ReceivedMessage(from, new EnvelopeHeader(_factory, peer, 1, 1), chunk));
            return transfers.ActiveIncoming == before + 1;
        }

        var busy = Guid.NewGuid();
        for (var i = 0; i < 8; i++) Assert.True(await Open(busy, 100_000));
        Assert.False(await Open(busy, 100_000)); // the 9th from one peer
        Assert.Equal(8 * 1000, transfers.ReservedBytes); // chunks held, not declared sizes

        Assert.True(await Open(Guid.NewGuid(), 4 * 1024 * 1024));
        Assert.True(await Open(Guid.NewGuid(), 4 * 1024 * 1024));
        Assert.True(await Open(Guid.NewGuid(), 4 * 1024 * 1024));
        Assert.False(await Open(Guid.NewGuid(), 4 * 1024 * 1024)); // would pass 16 MiB declared
        Assert.Equal(2, metrics.RejectedCount(TransferService.Refused));
    }

    // L2-046 AC1: random and mutated datagrams never crash decoding, and none allocates more than 64 KiB.
    [Fact]
    public async Task Fuzzed_datagrams_never_crash_and_never_allocate_more_than_64_KiB()
    {
        var count = Environment.GetEnvironmentVariable("TUTTI_LONG") == "1" ? 1_000_000 : 100_000;
        var random = new Random(46);
        var metrics = new MeshMetrics();
        var transfers = NewTransfers(_network.Join("fuzz-receiver"), metrics);
        var sender = NewSender();
        var from = new IPEndPoint(IPAddress.Parse("10.77.0.60"), 47701);
        var templates = new MeshMessage[]
        {
            new Announce("Mac", 1, from, ["agent:claude"], 2, 1, true, [Guid.NewGuid()], [new DigestEntry(Guid.NewGuid(), 5)]),
            new Leave(), new Ack(3), new EventsRequest(Guid.NewGuid(), 1, 9) { MessageId = 4 },
            new TransferChunk(Guid.NewGuid(), TransferKind.Prompt, 1500, 2, RandomNumberGenerator.GetBytes(32), 1, new byte[500]),
            new Nack(Guid.NewGuid(), false, [1, 2, 3]) { MessageId = 5 }, new TransferComplete(Guid.NewGuid()) { MessageId = 6 },
            new SecretRotation(RandomNumberGenerator.GetBytes(32), 99) { MessageId = 7 }, new KeyRetired(),
        };
        var bodies = templates.Select(MessageBodies.Write).ToArray();
        var valid = templates.Select(t => sender.Seal(t)).ToArray();
        long worst = 0;
        var worstAt = "";

        for (var i = 0; i < count; i++)
        {
            byte[] datagram;
            switch (i % 3)
            {
                case 0: // random bytes, sometimes with the magic
                    datagram = new byte[random.Next(0, 1400)];
                    random.NextBytes(datagram);
                    if (datagram.Length >= 4 && random.Next(2) == 0) "TUTI"u8.CopyTo(datagram);
                    break;
                case 1: // a valid datagram with random bit flips
                    datagram = valid[random.Next(valid.Length)].ToArray();
                    for (var f = random.Next(1, 4); f > 0; f--) datagram[random.Next(datagram.Length)] ^= (byte)(1 << random.Next(8));
                    break;
                default: // an authenticated datagram whose body is mutated or random: what a hostile member could send
                    var t = random.Next(templates.Length);
                    var body = random.Next(4) == 0 ? new byte[random.Next(0, 1100)] : bodies[t].ToArray();
                    if (body.Length > 0) for (var f = random.Next(1, 6); f > 0; f--) body[random.Next(body.Length)] = (byte)random.Next(256);
                    if (random.Next(4) == 0) body = body.AsSpan(0, random.Next(0, body.Length + 1)).ToArray();
                    var type = random.Next(8) == 0 ? (MeshMessageType)random.Next(256) : templates[t].Type;
                    datagram = _codec.SealBody(new EnvelopeHeader(_factory, Guid.NewGuid(), (ulong)i + 1, 1), type, body);
                    break;
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            var opened = _codec.Open(datagram);
            if (opened.Accepted) await transfers.HandleAsync(new ReceivedMessage(from, opened.Header!.Value, opened.Message!));
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (allocated > worst) { worst = allocated; worstAt = $"datagram {i} (case {i % 3}, {datagram.Length} bytes, {opened.Rejection ?? opened.Message!.Type.ToString()})"; }
        }

        Assert.True(worst <= 64 * 1024, $"one datagram allocated {worst} bytes: {worstAt}");
    }
}
