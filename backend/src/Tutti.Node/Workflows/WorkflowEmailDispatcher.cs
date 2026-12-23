using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Hosting;

namespace Tutti.Node.Workflows;

/// <summary>Send on the originating node, outside workflow scheduling and ledger transactions (L2-257).</summary>
public sealed class WorkflowEmailDispatcher(WorkflowNotifications queue, WorkflowEmailSettings settings,
    IWorkflowMailer mailer, TimeProvider time, CurrentFactory factory, NodeHealth health, WebHostOptions web,
    ILogger<WorkflowEmailDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var recover = true;
        while (!stoppingToken.IsCancellationRequested)
        {
            if (health.CanJoinMesh)
            {
                try
                {
                    var member = await factory.WaitAsync(stoppingToken);
                    if (recover) queue.Recover();
                    recover = false;
                    if (queue.Claim() is not { } item)
                    {
                        await queue.WaitAsync(stoppingToken);
                        continue;
                    }
                    var result = await Deliver(item, member, stoppingToken);
                    queue.Finish(item, result);
                    continue;
                }
                catch (Exception) when (!stoppingToken.IsCancellationRequested)
                {
                    recover = true;
                    logger.LogWarning("Could not update workflow email delivery");
                }
            }
            await Task.Delay(TimeSpan.FromSeconds(2), time, stoppingToken);
        }
    }

    private async Task<string> Deliver(WorkflowNotification item, FactoryMembership member, CancellationToken stoppingToken)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeout.Token);
        try
        {
            var account = await settings.ReadAsync(linked.Token);
            if (account is null) return "Missing";
            if (factory.Membership != member || !queue.StillPaused(item)) return "Failed";
            var title = string.Join(' ', item.Title.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
            // The configured loopback port also works on installations without a local HTTPS proxy.
            var body = $"""
                {title}
                Step {item.CardId} is paused and needs your attention.

                Open this run on the computer that started it. Follow the instructions, then choose Continue.
                http://localhost:{web.Port}/workflows/{item.RunId}
                """;
            await mailer.SendAsync(account, "Tutti workflow needs your attention", body, linked.Token);
            return "Sent";
        }
        catch (Exception) when (!stoppingToken.IsCancellationRequested)
        {
            // A provider or credential-store error can contain account details. Report only a safe outcome.
            logger.LogWarning("Could not send email for workflow {RunId} step {CardId}", item.RunId, item.CardId);
            return "Failed";
        }
    }
}
