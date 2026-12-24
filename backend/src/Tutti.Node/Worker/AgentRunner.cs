using Tutti.Node.Seams;

namespace Tutti.Node.Worker;

/// <summary>The real <see cref="IAgentRunner"/>: starts the agent CLI through the process seam (ADR-0002).</summary>
public sealed class AgentRunner(IProcessRunner processes) : IAgentRunner
{
    public async Task<AgentRunResult> RunAsync(AgentRunRequest request, Func<string, ValueTask> onOutput, CancellationToken cancellationToken)
    {
        var result = await processes.RunAsync(
            new ProcessSpec(request.Executable, request.Arguments, request.WorkingDirectory, request.Timeout, request.Environment, request.StandardInput)
            {
                OnStarted = request.Started,
            }, onOutput, cancellationToken);
        return new AgentRunResult(result.ExitCode, result.TimedOut, result.StartError);
    }
}
