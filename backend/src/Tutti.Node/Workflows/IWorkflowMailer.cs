using System.Net.Mail;

namespace Tutti.Node.Workflows;

public interface IWorkflowMailer
{
    Task SendAsync(WorkflowEmailAccount account, MailMessage message, CancellationToken ct);
}
