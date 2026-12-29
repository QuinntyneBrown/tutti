using Tutti.Node.Health;
using Tutti.Node.Identity;

namespace Tutti.Node.Storage;

/// <summary>
/// Opens the database and loads the node identity before anything else starts. A failure
/// is logged with the database path and recorded as unhealthy storage; the local API keeps
/// running so the owner can see what is wrong (L2-018 AC3).
/// </summary>
public sealed class StorageStartup(NodeDatabase database, NodeIdentityStore identities, NodeHealth health, CurrentNode current, ILogger<StorageStartup> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            database.Initialize();
            current.Identity = identities.LoadOrCreate();
            health.SetStorage(new ComponentHealth(HealthState.Healthy));
            logger.LogInformation("Storage ready at {DatabasePath}; node {NodeId} ({NodeName})", database.Path, current.Identity.NodeId, current.Identity.Name);
        }
        catch (Exception ex)
        {
            health.SetStorage(new ComponentHealth(HealthState.Unhealthy, "The node database cannot be opened."));
            logger.LogError(ex, "Cannot open the node database at {DatabasePath}: {Reason}", database.Path, ex.Message);
        }
        if (current.Identity is not null)
        {
            try { Workflows.WorkflowBundle.Install(database, HealthReport.Version); }
            catch (Exception ex)
            {
                // Rollback leaves the previous templates and version intact for a retry next start.
                logger.LogError(ex, "Could not install the Software Development workflow template.");
            }
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Holds this node's identity once storage has loaded it.</summary>
public sealed class CurrentNode
{
    public NodeIdentity? Identity { get; set; }
}
