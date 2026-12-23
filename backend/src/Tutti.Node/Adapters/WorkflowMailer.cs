using System.Net;
using System.Net.Mail;
using Tutti.Node.Seams;
using Tutti.Node.Workflows;

namespace Tutti.Node.Adapters;

/// <summary>One account sends to itself. Require STARTTLS before authenticating.</summary>
public sealed class WorkflowMailer : IWorkflowMailer
{
    public async Task SendAsync(WorkflowEmailAccount account, string subject, string body, CancellationToken ct)
    {
        RealWorldGuard.Check("SMTP");
        using var message = new MailMessage(account.Email, account.Email, subject, body);
        using var client = new SmtpClient(account.Host, account.Port)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Credentials = new NetworkCredential(account.Username, account.Password),
        };
        await client.SendMailAsync(message, ct);
    }
}
