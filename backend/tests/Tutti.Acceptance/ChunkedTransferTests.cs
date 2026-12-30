// Traces to: L2-015
using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class ChunkedTransferTests : IDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
    private readonly SimulatedNetwork _network;
    private readonly CancellationTokenSource _stop = new();
    private readonly EnvelopeCodec _codec = new(MeshKey.Derive(RandomNumberGenerator.GetBytes(32)));
    private readonly Guid _factory = Guid.NewGuid();

    public ChunkedTransferTests() => _network = new SimulatedNetwork(_time, seed: 15);

    public void Dispose() => _stop.Cancel();

    private sealed record End(Guid Id, IMeshTransport Transport, MeshSender Sender, ReliableMessenger Messenger, TransferService Transfers,
        MeshMetrics Metrics, List<CompletedTransfer> Completed, List<ReceivedMessage> Directed);

    private End Start(string name)
    {
        var transport = _network.Join(name);
        var id = Guid.NewGuid();
        var database = new NodeDatabase(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-tx-").FullName));
        database.Initialize();
        var sequences = new SequenceCounter(database);
        var clock = new LedgerClock(_time);
        var sender = new MeshSender(_codec, sequences, clock, _factory, id);
        var messenger = new ReliableMessenger(sender, transport, sequences, _time);
        var metrics = new MeshMetrics();
        var transfers = new TransferService(sender, transport, messenger, _time, metrics);
        var completed = new List<CompletedTransfer>();
        var directed = new List<ReceivedMessage>();
        transfers.Completed += c => { lock (completed) completed.Add(c); return ValueTask.CompletedTask; };
        messenger.Received += m => { lock (directed) directed.Add(m); return ValueTask.CompletedTask; };
        _ = new MeshInbox(_codec, metrics, new ReplayGuard(_time), clock).RunAsync(transport, async m =>
        {
            if (await messenger.HandleAsync(m)) return;
            await transfers.HandleAsync(m);
        }, _stop.Token);
        _ = transfers.RunAsync(_stop.Token);
        return new End(id, transport, sender, messenger, transfers, metrics, completed, directed);
    }

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 100)
    {
        var started = _time.GetUtcNow();
        while (!task.IsCompleted)
        {
            await Task.Delay(1);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            Assert.True(_time.GetUtcNow() - started < TimeSpan.FromSeconds(60), "the transfer never finished");
        }
        return await task;
    }

    private async Task Advance(TimeSpan total, int stepMs = 100)
    {
        for (var moved = TimeSpan.Zero; moved < total; moved += TimeSpan.FromMilliseconds(stepMs))
        {
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            await Task.Delay(1);
        }
    }

    /// <summary>The chunks of a payload as an honest sender would cut them, with an optional false hash.</summary>
    private static List<TransferChunk> Chunks(byte[] payload, Guid id, byte[]? sha = null, int? declaredLength = null)
    {
        sha ??= SHA256.HashData(payload);
        var length = declaredLength ?? payload.Length;
        var count = (length + TransferService.ChunkSize - 1) / TransferService.ChunkSize;
        return Enumerable.Range(0, (payload.Length + TransferService.ChunkSize - 1) / TransferService.ChunkSize)
            .Select(i => new TransferChunk(id, TransferKind.Prompt, length, count, sha, i,
                payload.AsSpan(i * TransferService.ChunkSize, Math.Min(TransferService.ChunkSize, payload.Length - i * TransferService.ChunkSize)).ToArray()))
            .ToList();
    }

    // L2-015 AC1: a 64 KiB prompt over 10 % random loss is rebuilt byte for byte.
    [Fact]
    public async Task A_64_KiB_prompt_survives_ten_percent_loss()
    {
        var a = Start("a");
        var b = Start("b");
        var prompt = RandomNumberGenerator.GetBytes(64 * 1024);
        _network.LossRate = 0.10;

        long repeated = 0;
        var outcome = await Drive(a.Transfers.SendAsync(b.Id, b.Transport.LocalEndpoint, TransferKind.Prompt, prompt, _stop.Token,
            bytes => repeated = bytes));
        Assert.True(repeated > 0);

        Assert.Equal(TransferOutcome.Completed, outcome);
        var got = Assert.Single(b.Completed);
        Assert.Equal(a.Id, got.Sender);
        Assert.Equal(TransferKind.Prompt, got.Kind);
        Assert.Equal(SHA256.HashData(prompt), SHA256.HashData(got.Payload));
        Assert.Equal(prompt, got.Payload);
        Assert.Equal(0, b.Transfers.ReservedBytes); // the finished buffer is handed over, not kept
    }

    // L2-015: a payload that fits in one chunk, and every chunk lost once, still arrives.
    [Fact]
    public async Task A_transfer_whose_chunks_are_all_lost_once_still_arrives()
    {
        var a = Start("a");
        var b = Start("b");
        var dropped = 0;
        _network.DropWhen = (f, t) => f == "a" && t == "b" && Interlocked.Increment(ref dropped) <= 3;

        var outcome = await Drive(a.Transfers.SendAsync(b.Id, b.Transport.LocalEndpoint, TransferKind.Result, RandomNumberGenerator.GetBytes(2500), _stop.Token));

        Assert.Equal(TransferOutcome.Completed, outcome);
        Assert.Single(b.Completed);
    }

    // L2-015 AC2: a transfer declaring more than 4 MiB is refused on its first chunk, with nothing reserved.
    [Fact]
    public async Task A_transfer_over_four_mebibytes_is_refused_without_reserving_memory()
    {
        var a = Start("a");
        var b = Start("b");
        var id = Guid.NewGuid();
        var first = Chunks(RandomNumberGenerator.GetBytes(TransferService.ChunkSize), id, declaredLength: TransferService.MaxPayload + 1)[0];

        await a.Transport.SendUnicastAsync(b.Transport.LocalEndpoint, a.Sender.Seal(first));
        await a.Transport.SendUnicastAsync(b.Transport.LocalEndpoint, a.Sender.Seal(first with { Index = 1 }));
        await Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(0, b.Transfers.ActiveIncoming);
        Assert.Equal(0, b.Transfers.ReservedBytes);
        Assert.Equal(1, b.Metrics.RejectedCount("transfer-refused"));
        Assert.Empty(b.Completed);
        Assert.Throws<ArgumentException>(() => { a.Transfers.SendAsync(b.Id, b.Transport.LocalEndpoint, TransferKind.Output, new byte[TransferService.MaxPayload + 1], _stop.Token).GetAwaiter().GetResult(); });
    }

    // L2-015 AC3: a payload whose hash does not match is thrown away and asked for again once.
    [Fact]
    public async Task A_hash_mismatch_asks_for_the_whole_transfer_once_then_drops_it()
    {
        var a = Start("a");
        var b = Start("b");
        var id = Guid.NewGuid();
        var chunks = Chunks(RandomNumberGenerator.GetBytes(3500), id, sha: RandomNumberGenerator.GetBytes(32));

        foreach (var chunk in chunks) await a.Transport.SendUnicastAsync(b.Transport.LocalEndpoint, a.Sender.Seal(chunk));
        await Advance(TimeSpan.FromSeconds(1));
        var whole = Assert.Single(a.Directed.Select(d => d.Message).OfType<Nack>(), n => n.Whole);
        Assert.Equal(id, whole.TransferId);

        foreach (var chunk in chunks) await a.Transport.SendUnicastAsync(b.Transport.LocalEndpoint, a.Sender.Seal(chunk));
        await Advance(TimeSpan.FromSeconds(2));

        Assert.Single(a.Directed.Select(d => d.Message).OfType<Nack>(), n => n.Whole); // asked again only once
        Assert.Empty(b.Completed);
        Assert.Equal(0, b.Transfers.ActiveIncoming);
        Assert.Equal(0, b.Transfers.ReservedBytes);
        Assert.Equal(1, b.Metrics.RejectedCount("transfer-hash-mismatch"));
    }

    // L2-015 AC4: a transfer still incomplete after 30 s is dropped and its buffers freed.
    [Fact]
    public async Task An_incomplete_transfer_is_freed_after_thirty_seconds()
    {
        var a = Start("a");
        var b = Start("b");
        var chunks = Chunks(RandomNumberGenerator.GetBytes(66_000), Guid.NewGuid());

        foreach (var chunk in chunks.Take(3)) await a.Transport.SendUnicastAsync(b.Transport.LocalEndpoint, a.Sender.Seal(chunk));
        await Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, b.Transfers.ActiveIncoming);
        Assert.Equal(3000, b.Transfers.ReservedBytes); // only the chunks that arrived (L2-046)
        Assert.Contains(a.Directed.Select(d => d.Message).OfType<Nack>(), n => !n.Whole && n.Missing.Contains(3));

        await Advance(TimeSpan.FromSeconds(30), stepMs: 500);

        Assert.Equal(0, b.Transfers.ActiveIncoming);
        Assert.Equal(0, b.Transfers.ReservedBytes);
        Assert.Empty(b.Completed);
    }

    // L2-015 AC5: only a newly filled slot resets the gap timer.
    [Fact]
    public async Task A_duplicate_tail_does_not_delay_recovery_of_a_missing_middle_chunk()
    {
        var a = Start("a");
        var b = Start("b");
        var payload = Enumerable.Range(0, 2500).Select(i => (byte)(i % 251)).ToArray();
        var id = Guid.NewGuid();
        var chunks = Chunks(payload, id);
        var request = new TaskCompletionSource<Nack>(TaskCreationOptions.RunContinuationsAsynchronously);
        a.Messenger.Received += message =>
        {
            if (message.Message is Nack nack) request.TrySetResult(nack);
            return ValueTask.CompletedTask;
        };
        ulong sequence = 0;
        ValueTask<bool> Deliver(int index) => b.Transfers.HandleAsync(new ReceivedMessage(
            a.Transport.LocalEndpoint, new EnvelopeHeader(_factory, a.Id, ++sequence, 1), chunks[index]));

        await Deliver(2);
        await Deliver(0);
        _time.Advance(TimeSpan.FromMilliseconds(100));
        await Deliver(2);
        Assert.Equal(1500, b.Transfers.ReservedBytes);
        Assert.Empty(b.Completed);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        var nack = await request.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(id, nack.TransferId);
        Assert.False(nack.Whole);
        Assert.Equal(1, Assert.Single(nack.Missing));

        await Deliver(1);
        await Deliver(2);
        Assert.Equal(payload, Assert.Single(b.Completed).Payload);
        Assert.Equal(0, b.Transfers.ReservedBytes);
        Assert.Equal(0, b.Transfers.ActiveIncoming);
    }

    // L2-015: each chunk, with its envelope, fits in one datagram.
    [Fact]
    public void A_full_chunk_fits_in_one_datagram()
    {
        var chunk = Chunks(RandomNumberGenerator.GetBytes(TransferService.ChunkSize), Guid.NewGuid())[0];
        var datagram = _codec.Seal(new EnvelopeHeader(_factory, Guid.NewGuid(), 1, 1), chunk);
        Assert.True(datagram.Length <= EnvelopeLayout.DefaultMaxDatagram, $"{datagram.Length} bytes");
        Assert.Equal(chunk, _codec.Open(datagram).Message);
    }
}
