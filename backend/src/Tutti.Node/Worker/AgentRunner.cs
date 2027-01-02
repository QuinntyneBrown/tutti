using Tutti.Node.Seams;

namespace Tutti.Node.Worker;

/// <summary>The real <see cref="IAgentRunner"/>: starts the agent CLI through the process seam (ADR-0002).</summary>
public sealed class AgentRunner(IProcessRunner processes) : IAgentRunner
{
    public async Task<AgentRunResult> RunAsync(AgentRunRequest request, Func<string, ValueTask> onOutput, CancellationToken cancellationToken)
    {
        // ProcessRunner removes null entries from the inherited child environment.
        var environment = request.Environment is null
            ? new Dictionary<string, string?>()
            : new Dictionary<string, string?>(request.Environment);
        environment["Tutti__Issues__Directory"] = null;
        environment["Tutti__Issues__AutoPublish"] = null;
        // A build server shared with another job would end with this one (L2-353).
        environment["MSBUILDDISABLENODEREUSE"] = "1";
        var result = await processes.RunAsync(
            new ProcessSpec(request.Executable, request.Arguments, request.WorkingDirectory, request.Timeout, environment, request.StandardInput)
            {
                OnStarted = request.Started,
                Scope = request.Scope,
            }, onOutput, cancellationToken);
        return new AgentRunResult(result.ExitCode, result.TimedOut, result.StartError);
    }
}
