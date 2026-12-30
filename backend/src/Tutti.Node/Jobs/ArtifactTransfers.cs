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
internal sealed partial class ArtifactTransfers(ArtifactLibrary library, MeshSession session, CurrentNode local, PeerTable peers, LedgerStore ledger,
    ArtifactStore files, TimeProvider time, ILogger<ArtifactTransfers> logger) : IHostedService
{
    private const int Block = 128_000;
    private const int RequestSize = 16 * 3 + 4; // request ID, job ID, file ID, byte offset
    private const int Header = 17; // request ID and found flag
    private readonly ConcurrentDictionary<(Guid Peer, Guid Request), TaskCompletionSource<byte[]>> _pending = new();
    private readonly SemaphoreSlim _submissions = new(4);
    private readonly SemaphoreSlim _serving = new(4);
    private readonly Dictionary<Guid, PeerQueue> _queues = [];

    private sealed class PeerQueue
    {
        public readonly SemaphoreSlim Turn = new(1, 1);
        public int Users;
        public long ReadyAt;
    }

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
            if (offset < 0 || session.Current != mesh) return;
            byte[]? bytes;
            if (jobId == Guid.Empty) bytes = SharedBlock(fileId, offset);
            else
            {
                if (offset >= ArtifactCollector.MaxFile || offset % Block != 0) return;
                var job = ledger.GetJob(jobId);
                ArtifactInfo? info = null;
                if (job is not null && !job.Draft.LocalOnly)
                {
                    if (job.Node == mesh.NodeId) info = job.Result?.Artifacts?.FirstOrDefault(f => f.Id == fileId);
                    if ((job.LastAttempt?.ArtifactNode ?? job.PreviousRun?.Node ?? job.Node) == mesh.NodeId)
                        info ??= job.LastAttempt?.Artifacts?.FirstOrDefault(f => f.Id == fileId);
                }
                bytes = info is not null && offset <= info.Size ? files.Read(jobId, fileId, offset, Block) : null;
            }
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

    // Keep a producer's budget between downloads, until its last block has been replenished.
    private PeerQueue JoinQueue(Guid producer)
    {
        lock (_queues)
        {
            var now = time.GetTimestamp();
            foreach (var old in _queues.Where(p => p.Value.Users == 0 && p.Value.ReadyAt <= now).Select(p => p.Key).ToArray())
                _queues.Remove(old);
            if (!_queues.TryGetValue(producer, out var queue)) _queues[producer] = queue = new PeerQueue();
            queue.Users++;
            return queue;
        }
    }

    // L2-046, L2-097. A delayed reply must not use up the interval reserved for the next block.
    // Hold one turn per producer through the response, then start the cooldown from completion.
    private async Task<byte[]> RequestBlockAsync(ActiveMesh mesh, PeerQueue queue, Guid producer, IPEndPoint destination,
        Guid job, Guid file, int offset, int count, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10), time);
        using var token = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        await queue.Turn.WaitAsync(token.Token);
        try
        {
            var now = time.GetTimestamp();
            if (queue.ReadyAt > now) await Task.Delay(time.GetElapsedTime(now, queue.ReadyAt), time, token.Token);
            if (session.Current != mesh) return [];

            var request = Guid.NewGuid();
            var query = new byte[RequestSize];
            request.TryWriteBytes(query);
            job.TryWriteBytes(query.AsSpan(16));
            file.TryWriteBytes(query.AsSpan(32));
            BinaryPrimitives.WriteInt32LittleEndian(query.AsSpan(48), offset);
            var wait = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[(producer, request)] = wait;
            try
            {
                if (await mesh.Transfers.SendAsync(producer, destination, TransferKind.ArtifactRequest, query, token.Token)
                    != TransferOutcome.Completed) return [];
                return await wait.Task.WaitAsync(token.Token);
            }
            finally
            {
                _pending.TryRemove((producer, request), out _);
                // Include control packets and leave 10% for presence and live job traffic.
                var packets = (count + Header + TransferService.ChunkSize - 1) / TransferService.ChunkSize + 3;
                queue.ReadyAt = time.GetTimestamp() + (long)Math.Ceiling(packets * (double)time.TimestampFrequency / (PeerRateLimiter.PerSecond * 0.9));
            }
        }
        finally { queue.Turn.Release(); }
    }

    internal bool Deleted(Guid id) => library.Records(id).Any(row => row.Deleted);

    // The ledger can arrive before the artifact catalog. Only request an exact published revision.
    internal async Task<string?> Original(JobState job, ArtifactInfo info, CancellationToken ct)
    {
        if (Deleted(info.Id) || job.Node is not Guid node) return null;
        var row = library.Find(info.Id, info.Id);
        if (row is null && !job.Draft.LocalOnly && node != local.Identity?.NodeId)
        {
            var stamp = job.CompletedAt ?? DateTimeOffset.UnixEpoch;
            row = new LibraryFile(info.Id, info.Id, node, info.Name, "", "application/octet-stream", info.Size,
                info.Sha256, stamp, DateTimeOffset.UnixEpoch, JobId: job.JobId);
            library.Merge(row);
        }
        if (row is null || row.JobId != job.JobId || row.Sha256 != info.Sha256 || row.Size != info.Size ||
            !await EnsureCopyAsync(row, ct)) return null;
        var path = library.Location(info.Id);
        await using var stream = File.OpenRead(path);
        var digest = await System.Security.Cryptography.SHA256.HashDataAsync(stream, ct);
        return stream.Length == info.Size && Convert.ToHexStringLower(digest) == info.Sha256 ? path : null;
    }

    public async Task<(byte[]? Bytes, bool Unavailable)> FetchAsync(JobState job, ArtifactInfo info, CancellationToken ct, bool preferReplica = false)
    {
        if (Deleted(info.Id)) return (null, false);
        if (job.Draft.LocalOnly || job.Node == local.Identity?.NodeId) return (files.Read(job.JobId, info.Id), false);
        var peer = peers.Snapshot().FirstOrDefault(p => p.NodeId == job.Node && p.Status is PeerStatus.Online or PeerStatus.Suspect);
        // A presence announcement does not guarantee that the producer can serve blocks.
        // Only use the original, immutable version for workflow inputs.
        if ((preferReplica || peer is null) && info.Size is >= 0 and <= ArtifactCollector.MaxFile &&
            library.Find(info.Id, info.Id) is { Deleted: false } stored && stored.JobId == job.JobId &&
            stored.Sha256 == info.Sha256 && stored.Size == info.Size)
        {
            try
            {
                var path = library.Location(info.Id);
                if (new FileInfo(path).Length == info.Size)
                {
                    var copy = await File.ReadAllBytesAsync(path, ct);
                    if (info.Matches(copy) && !Deleted(info.Id)) return (copy, false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogDebug("Local input replica unavailable for job {JobId}", job.JobId);
            }
            if (Deleted(info.Id)) return (null, false);
        }
        if (session.Current is not { } mesh || peer is null || !IPAddress.TryParse(peer.Address, out var address) ||
            info.Size is < 0 or > ArtifactCollector.MaxFile || !_submissions.Wait(0)) return (null, true);
        var queue = JoinQueue(peer.NodeId);
        try
        {
            var destination = new IPEndPoint(address, peer.Port);
            var content = new byte[info.Size];
            var offset = 0;
            do
            {
                var count = Math.Min(Block, info.Size - offset);
                var result = await RequestBlockAsync(mesh, queue, peer.NodeId, destination, job.JobId, info.Id, offset, count, ct);
                if (result.Length == Header && result[16] == 0) return (null, false);
                if (result.Length != Header + count || result[16] != 1) return (null, true);
                result.AsSpan(Header).CopyTo(content.AsSpan(offset));
                offset += count;
            } while (offset < content.Length);
            return (content, false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return (null, true); }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or System.Net.Sockets.SocketException)
        {
            logger.LogWarning(ex, "Could not retrieve job {JobId} artifact", job.JobId);
            return (null, true);
        }
        finally
        {
            lock (_queues) queue.Users--;
            _submissions.Release();
        }
    }
}
