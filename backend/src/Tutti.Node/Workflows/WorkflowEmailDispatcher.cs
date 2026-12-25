using System.Net.Mail;
using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Hosting;

namespace Tutti.Node.Workflows;

/// <summary>Send on the originating node, outside workflow scheduling and ledger transactions (L2-257).</summary>
public sealed class WorkflowEmailDispatcher(WorkflowNotifications queue, WorkflowEvents events, WorkflowEmailSettings settings,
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
                        if (events.Claim() is { } about)
                            events.Finish(about, await Deliver($"workflow {about.RunId}", member, () => true,
                                address => WorkflowEmail.Compose(address, about, web.Port), stoppingToken));
                        else
                            await queue.WaitAsync(stoppingToken);
                        continue;
                    }
                    var result = await Deliver($"workflow {item.RunId} step {item.CardId}", member, () => queue.StillPaused(item),
                        address => WorkflowEmail.Compose(address, item, web.Port), stoppingToken);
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

    private async Task<string> Deliver(string about, FactoryMembership member, Func<bool> wanted, Func<string, MailMessage> compose, CancellationToken stoppingToken)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeout.Token);
        try
        {
            var account = await settings.ReadAsync(linked.Token);
            if (account is null) return "Missing";
            if (factory.Membership != member || !wanted()) return "Failed";
            using var message = compose(account.Email);
            await mailer.SendAsync(account, message, linked.Token);
            return "Sent";
        }
        catch (Exception) when (!stoppingToken.IsCancellationRequested)
        {
            // A provider or credential-store error can contain account details. Report only a safe outcome.
            logger.LogWarning("Could not send email for {About}", about);
            return "Failed";
        }
    }
}
