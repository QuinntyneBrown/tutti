using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using Tutti.Node.Seams;

namespace Tutti.Node.Mesh;

public enum TransferOutcome { Completed, PeerUnreachable, TimedOut }

/// <summary>A payload rebuilt and checked on this node.</summary>
public sealed record CompletedTransfer(Guid Sender, IPEndPoint From, TransferKind Kind, byte[] Payload);

/// <summary>
/// Sends and receives payloads larger than one datagram (L2-015): 1000-byte self-describing chunks,
/// <see cref="Nack"/> for gaps, <see cref="TransferComplete"/> once the SHA-256 matches, a 4 MiB cap checked
/// before anything is reserved, and a 30 s limit on every transfer.
/// </summary>
public sealed class TransferService
{
    public const int MaxPayload = 4 * 1024 * 1024;
    public const int ChunkSize = 1000;
    public const int MaxNackIndexes = 400;
    public const string Refused = "transfer-refused";
    public const string HashMismatch = "transfer-hash-mismatch";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan NackAfter = TimeSpan.FromMilliseconds(200);
    public static readonly TimeSpan ProbeAfter = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(100);

    private readonly MeshSender _sender;
    private readonly IMeshTransport _transport;
    private readonly ReliableMessenger _messenger;
    private readonly TimeProvider _time;
    private readonly MeshMetrics _metrics;
    private readonly ConcurrentDictionary<Guid, Outgoing> _outgoing = new();
    private readonly Lock _gate = new();
    private readonly Dictionary<(Guid Sender, Guid Transfer), Incoming> _incoming = [];
    private readonly Dictionary<(Guid Sender, Guid Transfer), (DateTimeOffset Until, bool Completed)> _finished = [];

    public TransferService(MeshSender sender, IMeshTransport transport, ReliableMessenger messenger, TimeProvider time, MeshMetrics metrics)
    {
        (_sender, _transport, _messenger, _time, _metrics) = (sender, transport, messenger, time, metrics);
        messenger.Received += OnDirectedAsync;
    }

    public event Func<CompletedTransfer, ValueTask>? Completed;

    public int ActiveIncoming
    {
        get { lock (_gate) return _incoming.Count; }
    }

    public long ReservedBytes
    {
        get { lock (_gate) return _incoming.Values.Sum(t => (long)t.Buffer.Length); }
    }

    public async Task<TransferOutcome> SendAsync(Guid peer, IPEndPoint to, TransferKind kind, byte[] payload, CancellationToken cancellationToken)
    {
        if (payload.Length is 0 or > MaxPayload)
            throw new ArgumentException($"A transfer carries 1 byte to {MaxPayload} bytes; this payload is {payload.Length}.", nameof(payload));

        var id = Guid.NewGuid();
        var sha = SHA256.HashData(payload);
        var count = (payload.Length + ChunkSize - 1) / ChunkSize;
        var chunks = Enumerable.Range(0, count)
            .Select(i => new TransferChunk(id, kind, payload.Length, count, sha, i,
                payload.AsSpan(i * ChunkSize, Math.Min(ChunkSize, payload.Length - i * ChunkSize)).ToArray()))
            .ToArray();
        var outgoing = new Outgoing(peer, to, chunks, _time.GetUtcNow());
        _outgoing[id] = outgoing;
        try
        {
            foreach (var chunk in chunks) await SendChunkAsync(to, chunk, cancellationToken);
            var deadline = _time.GetUtcNow() + Timeout;
            while (true)
            {
                var tick = Task.Delay(TickInterval, _time, cancellationToken);
                if (await Task.WhenAny(outgoing.Done.Task, tick) == outgoing.Done.Task) return TransferOutcome.Completed;
                cancellationToken.ThrowIfCancellationRequested();

                var now = _time.GetUtcNow();
                if (now >= deadline) return TransferOutcome.TimedOut;
                if (_messenger.IsUnreachable(peer)) return TransferOutcome.PeerUnreachable;
                if (now - outgoing.LastHeard >= ProbeAfter)
                {
                    // Nothing heard: resend the last chunk, so a receiver that lost every chunk still opens the transfer.
                    outgoing.LastHeard = now;
                    await SendChunkAsync(to, chunks[^1], cancellationToken);
                }
            }
        }
        finally
        {
            _outgoing.TryRemove(id, out _);
        }
    }

    /// <summary>Handles a TransferChunk; returns false for any other message.</summary>
    public async ValueTask<bool> HandleAsync(ReceivedMessage received)
    {
        if (received.Message is not TransferChunk chunk) return false;
        var key = (received.Header.Sender, chunk.TransferId);
        var now = _time.GetUtcNow();
        CompletedTransfer? done = null;
        var answerComplete = false;
        var askWhole = false;

        lock (_gate)
        {
            if (_finished.TryGetValue(key, out var finished))
            {
                answerComplete = finished.Completed; // a late copy: confirm again, never reopen
            }
            else
            {
                if (!_incoming.TryGetValue(key, out var transfer))
                {
                    // L2-015 AC2: check the declared header before reserving anything.
                    if (!ValidHeader(chunk))
                    {
                        _finished[key] = (now + Timeout, false);
                        _metrics.Rejected(Refused);
                        return true;
                    }
                    _incoming[key] = transfer = new Incoming(chunk, received.From, now);
                }

                if (!transfer.Matches(chunk) || !ValidChunk(chunk)) return true;
                transfer.LastChunk = now;
                if (!transfer.Received[chunk.Index])
                {
                    chunk.Data.CopyTo(transfer.Buffer, chunk.Index * ChunkSize);
                    transfer.Received[chunk.Index] = true;
                    transfer.Count++;
                }

                if (transfer.Count == transfer.ChunkCount)
                {
                    if (SHA256.HashData(transfer.Buffer).AsSpan().SequenceEqual(transfer.Sha256))
                    {
                        _incoming.Remove(key);
                        _finished[key] = (now + Timeout, true);
                        done = new CompletedTransfer(received.Header.Sender, received.From, transfer.Kind, transfer.Buffer);
                        answerComplete = true;
                    }
                    else if (!transfer.Retried)
                    {
                        // L2-015 AC3: throw the payload away and ask for the whole transfer again, once.
                        transfer.Retried = true;
                        Array.Clear(transfer.Received);
                        transfer.Count = 0;
                        askWhole = true;
                    }
                    else
                    {
                        _incoming.Remove(key);
                        _finished[key] = (now + Timeout, false);
                        _metrics.Rejected(HashMismatch);
                    }
                }
            }
        }

        if (done is not null && Completed is { } handlers)
            foreach (var handler in handlers.GetInvocationList().Cast<Func<CompletedTransfer, ValueTask>>())
                await handler(done);
        if (answerComplete) Fire(received.Header.Sender, received.From, new TransferComplete(chunk.TransferId));
        if (askWhole) Fire(received.Header.Sender, received.From, new Nack(chunk.TransferId, true, []));
        return true;
    }

    /// <summary>Sends Nacks for stalled transfers and drops expired ones, every 100 ms until cancelled.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TickInterval, _time);
            while (await timer.WaitForNextTickAsync(cancellationToken)) Tick();
        }
        catch (OperationCanceledException) { }
    }

    private void Tick()
    {
        var now = _time.GetUtcNow();
        var nacks = new List<(Guid Peer, IPEndPoint To, Nack Nack)>();
        lock (_gate)
        {
            foreach (var (key, transfer) in _incoming.ToList())
            {
                if (now - transfer.Started >= Timeout)
                {
                    _incoming.Remove(key); // L2-015 AC4: free the buffer
                    continue;
                }
                if (now - transfer.LastChunk < NackAfter || now - transfer.LastNack < NackAfter) continue;
                var missing = Enumerable.Range(0, transfer.ChunkCount).Where(i => !transfer.Received[i]).Take(MaxNackIndexes).ToList();
                if (missing.Count == 0) continue;
                transfer.LastNack = now;
                nacks.Add((key.Sender, transfer.From, new Nack(key.Transfer, false, missing)));
            }
            foreach (var (key, finished) in _finished.ToList())
                if (now >= finished.Until) _finished.Remove(key);
        }
        foreach (var (peer, to, nack) in nacks) Fire(peer, to, nack);
    }

    private async ValueTask OnDirectedAsync(ReceivedMessage received)
    {
        switch (received.Message)
        {
            case Nack nack when _outgoing.TryGetValue(nack.TransferId, out var outgoing) && outgoing.Peer == received.Header.Sender:
                outgoing.LastHeard = _time.GetUtcNow();
                var resend = nack.Whole ? outgoing.Chunks : nack.Missing.Where(i => i >= 0 && i < outgoing.Chunks.Length).Select(i => outgoing.Chunks[i]);
                foreach (var chunk in resend) await SendChunkAsync(outgoing.To, chunk, CancellationToken.None);
                break;
            case TransferComplete complete when _outgoing.TryGetValue(complete.TransferId, out var outgoing) && outgoing.Peer == received.Header.Sender:
                outgoing.Done.TrySetResult();
                break;
        }
    }

    private ValueTask SendChunkAsync(IPEndPoint to, TransferChunk chunk, CancellationToken cancellationToken) =>
        _transport.SendUnicastAsync(to, _sender.Seal(chunk), cancellationToken);

    // Nacks and confirmations are reliable directed messages; nobody waits on them here.
    private void Fire(Guid peer, IPEndPoint to, DirectedMessage message) =>
        _ = _messenger.SendAsync(peer, to, message, CancellationToken.None);

    private static bool ValidHeader(TransferChunk c) =>
        c.TotalLength is > 0 and <= MaxPayload
        && c.ChunkCount == (c.TotalLength + ChunkSize - 1) / ChunkSize
        && c.Sha256.Length == 32
        && Enum.IsDefined(c.Kind);

    private static bool ValidChunk(TransferChunk c) =>
        c.Index >= 0 && c.Index < c.ChunkCount
        && c.Data.Length == Math.Min(ChunkSize, c.TotalLength - c.Index * ChunkSize);

    private sealed class Outgoing(Guid peer, IPEndPoint to, TransferChunk[] chunks, DateTimeOffset now)
    {
        public Guid Peer { get; } = peer;
        public IPEndPoint To { get; } = to;
        public TransferChunk[] Chunks { get; } = chunks;
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public DateTimeOffset LastHeard { get; set; } = now;
    }

    private sealed class Incoming(TransferChunk first, IPEndPoint from, DateTimeOffset now)
    {
        public TransferKind Kind { get; } = first.Kind;
        public int ChunkCount { get; } = first.ChunkCount;
        public int TotalLength { get; } = first.TotalLength;
        public byte[] Sha256 { get; } = first.Sha256;
        public byte[] Buffer { get; } = new byte[first.TotalLength];
        public bool[] Received { get; } = new bool[first.ChunkCount];
        public IPEndPoint From { get; } = from;
        public DateTimeOffset Started { get; } = now;
        public DateTimeOffset LastChunk { get; set; } = now;
        public DateTimeOffset LastNack { get; set; } = DateTimeOffset.MinValue;
        public int Count { get; set; }
        public bool Retried { get; set; }

        public bool Matches(TransferChunk c) =>
            c.Kind == Kind && c.ChunkCount == ChunkCount && c.TotalLength == TotalLength && c.Sha256.AsSpan().SequenceEqual(Sha256);
    }
}
