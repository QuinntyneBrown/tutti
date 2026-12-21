using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Storage;
using Tutti.Node.Worker;

namespace Tutti.Node.Jobs;

/// <summary>L2-097. Pull one bounded block at a time, on the same authenticated transport
/// used for live output. No contents in broadcasts. Each reply belongs to one sender and nonce.</summary>
internal sealed class ArtifactTransfers(MeshSession session, CurrentNode local, PeerTable peers, LedgerStore ledger,
    ArtifactStore files, TimeProvider time, ILogger<ArtifactTransfers> logger) : IHostedService
{
    private const int Block = 128_000;
    private const int RequestSize = 16 * 3 + 4; // request ID, job ID, file ID, byte offset
    private const int Header = 17; // request ID and found flag
    private readonly ConcurrentDictionary<(Guid Peer, Guid Request), TaskCompletionSource<byte[]>> _pending = new();
    private readonly SemaphoreSlim _submissions = new(4);
    private readonly SemaphoreSlim _serving = new(4);
    private readonly Dictionary<Guid, long> _nextBlock = [];
    private ActiveMesh? _attached;

    public Task StartAsync(CancellationToken ct)
    {
        session.Changed += Attach;
        Attach(session.Current);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        session.Changed -= Attach;
        Attach(null);
        return Task.CompletedTask;
    }

    private void Attach(ActiveMesh? mesh)
    {
        lock (_pending)
        {
            if (ReferenceEquals(_attached, mesh)) return;
            if (_attached is { } old) old.Transfers.Completed -= Receive;
            foreach (var wait in _pending.Values) wait.TrySetResult([]);
            _attached = mesh;
            if (mesh is not null) mesh.Transfers.Completed += Receive;
        }
    }

    private ValueTask Receive(CompletedTransfer packet)
    {
        var data = packet.Payload;
        if (packet.Kind == TransferKind.ArtifactBlock && data.Length is >= Header and <= Header + Block)
        {
            if (_pending.TryGetValue((packet.Sender, new Guid(data.AsSpan(0, 16))), out var target))
                target.TrySetResult(data);
        }
        else if (packet.Kind == TransferKind.ArtifactRequest && data.Length == RequestSize &&
                 session.Current is { } mesh && _serving.Wait(0))
        {
            // Acknowledge transfers on the receive loop while this reply is in flight.
            _ = Task.Run(() => ServeAsync(mesh, packet));
        }
        return ValueTask.CompletedTask;
    }

    private async Task ServeAsync(ActiveMesh mesh, CompletedTransfer packet)
    {
        try
        {
            var data = packet.Payload;
            var jobId = new Guid(data.AsSpan(16, 16));
            var fileId = new Guid(data.AsSpan(32, 16));
            var offset = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(48));
            if (offset < 0 || offset >= ArtifactCollector.MaxFile || offset % Block != 0 || session.Current != mesh) return;
            var job = ledger.GetJob(jobId);
            var info = job?.Node == mesh.NodeId ? job.Result?.Artifacts?.FirstOrDefault(f => f.Id == fileId) : null;
            var bytes = info is not null && offset <= info.Size ? files.Read(jobId, fileId, offset, Block) : null;
            var reply = new byte[Header + (bytes?.Length ?? 0)];
            data.AsSpan(0, 16).CopyTo(reply);
            if (bytes is not null)
            {
                reply[16] = 1;
                bytes.CopyTo(reply, Header);
            }
            if (session.Current == mesh)
                await mesh.Transfers.SendAsync(packet.Sender, packet.From, TransferKind.ArtifactBlock, reply, CancellationToken.None);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Could not send an artifact block to {Peer}", packet.Sender); }
        finally { _serving.Release(); }
    }

    // L2-046. The receiver has one bucket per source, shared by all downloads.
    // Reserve send time across concurrent requests, leaving capacity for live job traffic.
    private Task PaceAsync(Guid peer, int size, CancellationToken ct)
    {
        lock (_nextBlock)
        {
            var now = time.GetTimestamp();
            foreach (var old in _nextBlock.Where(p => p.Value <= now).Select(p => p.Key).ToArray())
                _nextBlock.Remove(old);
            var start = _nextBlock.GetValueOrDefault(peer, now);
            var packets = (size + Header + TransferService.ChunkSize - 1) / TransferService.ChunkSize + 3;
            _nextBlock[peer] = start + (long)Math.Ceiling(packets * (double)time.TimestampFrequency / (PeerRateLimiter.PerSecond * 0.9));
            return start == now ? Task.CompletedTask : Task.Delay(time.GetElapsedTime(now, start), time, ct);
        }
    }

    public async Task<(byte[]? Bytes, bool Unavailable)> FetchAsync(JobState job, ArtifactInfo info, CancellationToken ct)
    {
        if (job.Node == local.Identity?.NodeId) return (files.Read(job.JobId, info.Id), false);
        var peer = peers.Snapshot().FirstOrDefault(p => p.NodeId == job.Node && p.Status is PeerStatus.Online or PeerStatus.Suspect);
        if (session.Current is not { } mesh || peer is null || !IPAddress.TryParse(peer.Address, out var address) ||
            info.Size is < 0 or > ArtifactCollector.MaxFile || !_submissions.Wait(0)) return (null, true);
        try
        {
            var destination = new IPEndPoint(address, peer.Port);
            var content = new byte[info.Size];
            var offset = 0;
            do
            {
                var count = Math.Min(Block, info.Size - offset);
                await PaceAsync(peer.NodeId, count, ct);
                if (session.Current != mesh) return (null, true);
                var request = Guid.NewGuid();
                var query = new byte[RequestSize];
                request.TryWriteBytes(query);
                job.JobId.TryWriteBytes(query.AsSpan(16));
                info.Id.TryWriteBytes(query.AsSpan(32));
                BinaryPrimitives.WriteInt32LittleEndian(query.AsSpan(48), offset);
                var wait = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pending[(peer.NodeId, request)] = wait;
                try
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10), time);
                    using var token = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
                    if (await mesh.Transfers.SendAsync(peer.NodeId, destination, TransferKind.ArtifactRequest, query, token.Token)
                        != TransferOutcome.Completed) return (null, true);
                    var result = await wait.Task.WaitAsync(token.Token);
                    if (result.Length == Header && result[16] == 0) return (null, false);
                    if (result.Length != Header + count || result[16] != 1) return (null, true);
                    result.AsSpan(Header).CopyTo(content.AsSpan(offset));
                    offset += count;
                }
                finally { _pending.TryRemove((peer.NodeId, request), out _); }
            } while (offset < content.Length);
            return (content, false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return (null, true); }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or System.Net.Sockets.SocketException)
        {
            logger.LogWarning(ex, "Could not retrieve job {JobId} artifact", job.JobId);
            return (null, true);
        }
        finally { _submissions.Release(); }
    }
}
