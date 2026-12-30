using System.Net;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Observability;
using Tutti.Node.Presence;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

// L2-335. Retry unanswered lookups independently of the run, including after a restart.
public sealed class ReportReferences(NodeDatabase database, MeshSession session, CurrentFactory factory, PeerTable peers,
    LedgerStore ledger, IssueStore issues, TimeProvider clock, ILogger<ReportReferences> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        session.Broadcast += Receive;
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), clock, token);
                try
                {
                    if (session.Current is { } mesh && factory.Membership?.FactoryId == mesh.FactoryId)
                        await Request(mesh, token);
                }
                catch (Exception ex) { logger.LogDebug(ex, "Worker issue lookup deferred"); }
            }
        }
        finally { session.Broadcast -= Receive; }
    }

    private async Task Request(ActiveMesh mesh, CancellationToken token)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE workflow_issue_refs SET retry=$later WHERE job IN
                (SELECT job FROM workflow_issue_refs WHERE number IS NULL AND retry <= $now ORDER BY retry LIMIT 32)
            RETURNING job, worker
            """;
        var now = clock.GetUtcNow();
        cmd.Parameters.AddWithValue("$now", now.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$later", now.AddMinutes(5).ToUnixTimeMilliseconds());
        var batch = new List<(Guid Job, Guid Worker)>();
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) batch.Add((reader.GetGuid(0), reader.GetGuid(1)));
        if (batch.Count == 0) return;
        var targets = peers.Snapshot();
        foreach (var (job, worker) in batch)
        {
            var peer = targets.FirstOrDefault(p => p.NodeId == worker);
            if (peer == null || !IPAddress.TryParse(peer.Address, out var address) || peer.Port is < 1 or > 65535) continue;
            if (session.Current != mesh) return;
            await mesh.Transport.SendUnicastAsync(new(address, peer.Port), mesh.Sender.Seal(new IssueReference(job, 0)), token);
        }
    }

    private async ValueTask Receive(ReceivedMessage message)
    {
        if (message.Message is not IssueReference reference || message.ViaGroup ||
            session.Current is not { } mesh || mesh.FactoryId != message.Header.FactoryId ||
            factory.Membership?.FactoryId != mesh.FactoryId) return;
        try
        {
            if (ledger.GetJob(reference.JobId) is not { Status: JobStatus.Failed, Draft.LocalOnly: false } job) return;
            var sender = message.Header.Sender;
            if (reference.Number == 0)
            {
                if (job.Node != mesh.NodeId || job.CreatedBy != sender || issues.Number(job.JobId) is not int number) return;
                var reply = reference with { Number = (uint)number };
                await mesh.Transport.SendUnicastAsync(message.From, mesh.Sender.Seal(reply), CancellationToken.None);
                return;
            }
            if (job.Node != sender || job.CreatedBy != mesh.NodeId || reference.Number > int.MaxValue) return;
            using var db = database.Open();
            using var tx = db.BeginTransaction();
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                UPDATE workflow_reports SET due=0 WHERE run_id IN
                    (SELECT run_id FROM workflow_issue_refs WHERE job=$job AND worker=$worker AND number IS NULL);
                UPDATE workflow_issue_refs SET number=$number WHERE job=$job AND worker=$worker AND number IS NULL;
                """;
            cmd.Parameters.AddWithValue("$job", job.JobId.ToString());
            cmd.Parameters.AddWithValue("$worker", sender.ToString());
            cmd.Parameters.AddWithValue("$number", (int)reference.Number);
            cmd.ExecuteNonQuery();
            tx.Commit();
        }
        catch (Exception ex) { logger.LogDebug(ex, "Could not confirm workflow issue"); }
    }
}
