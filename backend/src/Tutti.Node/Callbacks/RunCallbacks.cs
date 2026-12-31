using System.Text.Json;
using Tutti.Node.Health;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Node.Callbacks;

/// <summary>
/// Sends the callback of a workflow run that a client started, once the run is over (L2-285 AC4). It is signed and tried
/// again as a job's callback is; the plan is in the database, so it survives a restart.
/// </summary>
public sealed class RunCallbacks(ClientRuns runs, CallbackSender sender, TimeProvider time, NodeHealth health, ILogger<RunCallbacks> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (health.Storage.Status != HealthState.Unhealthy)
            {
                try { await Task.WhenAll(runs.Due(time.GetUtcNow()).Select(due => SendAsync(due, stoppingToken))); }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning(ex, "Could not send the callbacks of workflow runs"); }
            }
            await Task.Delay(TimeSpan.FromSeconds(2), time, stoppingToken);
        }
    }

    private async Task SendAsync(DueRunCallback due, CancellationToken ct)
    {
        var tried = await sender.SendAsync(due.Url, due.ClientId, due.Secret, due.DeliveryId, Body(due), ct);
        var tries = due.Attempts + 1;
        var state = tried.Delivered ? JobCallback.Sent : tried.Final || tries >= JobCallback.Tries ? JobCallback.Failed : JobCallback.Retrying;
        runs.Tried(due, state, tries, state == JobCallback.Retrying ? time.GetUtcNow() + JobCallback.Delays[tries - 1] : null);
        logger.Log(state == JobCallback.Failed ? LogLevel.Warning : LogLevel.Information,
            "Callback for workflow run {RunId} to {Url}: {Result} ({State})", due.RunId, due.Url, tried.Result, state);
    }

    public static byte[] Body(DueRunCallback due) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        type = due.Status switch { "Failed" => "run.failed", "Cancelled" => "run.cancelled", _ => "run.succeeded" },
        runId = due.RunId,
        workflowId = due.WorkflowId,
        title = due.Title,
        status = due.Status, lifecycle = "Done",
        occurredAt = due.EndedAt,
    }, LedgerJson.PublicOptions);
}
