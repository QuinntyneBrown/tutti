namespace Tutti.Node.Workflows;

public interface IWorkflowMailer
{
    Task SendAsync(WorkflowEmailAccount account, string subject, string body, CancellationToken ct);
}
