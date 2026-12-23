using System.Collections.Concurrent;
using Tutti.Node.Workflows;

namespace Tutti.Testing;

public sealed class FakeWorkflowMailer : IWorkflowMailer
{
    public ConcurrentQueue<(string Email, string Subject, string Body)> Attempts { get; } = new();
    public Func<CancellationToken, Task> Send { get; set; } = _ => Task.CompletedTask;

    public Task SendAsync(WorkflowEmailAccount account, string subject, string body, CancellationToken ct)
    {
        Attempts.Enqueue((account.Email, subject, body));
        return Send(ct);
    }
}
