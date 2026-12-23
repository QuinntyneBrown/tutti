using System.Collections.Concurrent;
using System.Net.Mail;
using Tutti.Node.Workflows;

namespace Tutti.Testing;

public sealed class FakeWorkflowMailer : IWorkflowMailer
{
    public ConcurrentQueue<(string Email, string Subject, string Body)> Attempts { get; } = new();
    public Func<MailMessage, CancellationToken, Task> Send { get; set; } = (_, _) => Task.CompletedTask;

    public Task SendAsync(WorkflowEmailAccount account, MailMessage message, CancellationToken ct)
    {
        Attempts.Enqueue((message.To.Single().Address, message.Subject, message.Body));
        return Send(message, ct);
    }
}
