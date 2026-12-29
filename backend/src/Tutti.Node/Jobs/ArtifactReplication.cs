using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;

namespace Tutti.Node.Jobs;

internal sealed class ArtifactReplication(ArtifactTransfers transfers, TimeProvider clock, ILogger<ArtifactReplication> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {

            try { await transfers.SyncAsync(stoppingToken); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogWarning(ex, "Artifact replication will retry");
            }
            await Task.Delay(TimeSpan.FromSeconds(5), clock, stoppingToken);
        }
    }
}

internal sealed partial class ArtifactTransfers
{
    private const int PageSize = 8;

    private byte[]? SharedBlock(Guid version, int offset)
    {
        if (version == Guid.Empty)
        {
            var page = library.Records().Where(f => !f.LocalOnly).OrderBy(f => f.Version).Skip(offset).Take(PageSize);
            var data = JsonSerializer.SerializeToUtf8Bytes(page);
            return data.Length <= Block ? data : null;
        }
        var row = library.ByVersion(version);
        if (row is not { LocalOnly: false } || library.Find(row.Id, version) is null || offset > row.Size || offset % Block != 0)
            return null;
        var path = library.Location(version);
        if (!File.Exists(path)) return null;
        using var input = File.OpenRead(path);
        input.Position = offset;
        var bytes = new byte[Math.Min(Block, row.Size - offset)];
        input.ReadExactly(bytes);
        return bytes;
    }

    private async Task<byte[]?> Pull(ActiveMesh mesh, Guid peer, Guid version, int offset, int count, CancellationToken ct)
    {
        var target = peers.Snapshot().FirstOrDefault(p => p.NodeId == peer && p.Status == PeerStatus.Online);
        if (target is null || !IPAddress.TryParse(target.Address, out var address)) return null;
        var queue = JoinQueue(peer);
        try
        {
            var packet = await RequestBlockAsync(mesh, queue, peer, new IPEndPoint(address, target.Port), Guid.Empty, version, offset, count, ct);
            return packet.Length >= Header && packet[16] == 1 ? packet[Header..] : null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
        finally { lock (_queues) queue.Users--; }
    }

    private long _indexed = -1;

    // Pre-library nodes stored bytes only on the producing node. Index their replicated
    // descriptors too, so a link still works while a factory is being upgraded.
    private void ImportExisting(CancellationToken ct)
    {
        var version = ledger.Version;
        if (_indexed == version || local.Identity is null) return;
        foreach (var (jobId, id) in library.Unindexed().ToArray())
        {
            ct.ThrowIfCancellationRequested();
            var job = ledger.GetJob(jobId);
            if (job?.Node is not Guid producer || job.Result?.Artifacts?.FirstOrDefault(f => f.Id == id) is not { } info) continue;
            var here = producer == local.Identity.NodeId;
            if (!here && job.Draft.LocalOnly) continue;
            if (here)
            {
                var bytes = files.Read(jobId, id);
                if (bytes is null || !info.Matches(bytes)) continue;
                var temp = library.Stage(id);
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, library.Location(id), overwrite: true);
            }
            var stamp = job.CompletedAt ?? DateTimeOffset.UnixEpoch;
            if (library.Records(id).Count == 0 && ledger.GetJob(jobId) is not null)
                library.Save(new LibraryFile(id, id, producer, info.Name, "", "application/octet-stream", info.Size,
                    info.Sha256, stamp, here ? stamp : DateTimeOffset.UnixEpoch, JobId: jobId,
                    WorkflowId: library.Workflow(jobId), LocalOnly: job.Draft.LocalOnly));
        }
        _indexed = version;
    }

    public async Task SyncAsync(CancellationToken ct)
    {
        ImportExisting(ct);
        if (session.Current is not { } mesh) return;
        var online = peers.Snapshot().Where(p => p.Status == PeerStatus.Online && p.NodeId != mesh.NodeId).Select(p => p.NodeId).ToArray();
        if (online.Length == 0) return;
        foreach (var peer in online)
        {
            for (var start = 0; ; start += PageSize)
            {
                var data = await Pull(mesh, peer, Guid.Empty, start, 4096, ct);
                if (data is null || session.Current != mesh) break;
                var page = JsonSerializer.Deserialize<LibraryFile[]>(data);
                if (page is null || page.Length > PageSize) break;
                foreach (var row in page) library.Merge(row);
                if (page.Length < PageSize) break;
            }
        }
        foreach (var row in library.Records())
        {
            if (row.LocalOnly || row.Deleted || row.Node == mesh.NodeId || File.Exists(library.Location(row.Version))) continue;
            if (online.Append(mesh.NodeId).Where(id => id != row.Node).Min() == mesh.NodeId)
                await EnsureCopyAsync(row, ct);
        }
    }

    public async Task<bool> EnsureCopyAsync(LibraryFile row, CancellationToken ct)
    {
        var path = library.Location(row.Version);
        if (File.Exists(path)) return true;
        if (row.LocalOnly || row.Size > library.Limit || session.Current is not { } mesh || library.Find(row.Id) is null) return false;
        var candidates = peers.Snapshot().Where(p => p.Status == PeerStatus.Online).Select(p => p.NodeId).OrderByDescending(id => id == row.Node);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        foreach (var peer in candidates)
        {
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                await using (var output = File.Create(temp))
                {
                    while (output.Length < row.Size)
                    {
                        var count = (int)Math.Min(Block, row.Size - output.Length);
                        var data = await Pull(mesh, peer, row.Version, (int)output.Length, count, ct);
                        if (data?.Length != count) break;
                        await output.WriteAsync(data, ct);
                    }
                    if (output.Length != row.Size) continue;
                    output.Position = 0;
                    if (Convert.ToHexStringLower(await SHA256.HashDataAsync(output, ct)) != row.Sha256) continue;
                }
                if (session.Current != mesh || library.Find(row.Id) is null) return false;
                File.Move(temp, path, overwrite: true);
                return true;
            }
            finally { File.Delete(temp); }
        }
        if (row.JobId is Guid jobId && row.Id == row.Version && row.Size <= Worker.ArtifactCollector.MaxFile &&
            ledger.GetJob(jobId) is { } job && job.Result?.Artifacts?.FirstOrDefault(f => f.Id == row.Id) is { } info)
        {
            var (bytes, _) = await FetchAsync(job, info, ct);
            if (bytes is not null && info.Matches(bytes) && info.Sha256 == row.Sha256 && session.Current == mesh && !Deleted(row.Id))
            {
                var temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
                try
                {
                    await File.WriteAllBytesAsync(temp, bytes, ct);
                    File.Move(temp, path, overwrite: true);
                    return true;
                }
                finally { File.Delete(temp); }
            }
        }
        return false;
    }
}
