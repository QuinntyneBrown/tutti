using Tutti.Node.Seams;

namespace Tutti.Node.Worker;

/// <summary>The real <see cref="IAgentRunner"/>: starts the agent CLI through the process seam (ADR-0002).</summary>
public sealed class AgentRunner(IProcessRunner processes) : IAgentRunner
{
    public async Task<AgentRunResult> RunAsync(AgentRunRequest request, Func<string, ValueTask> onOutput, CancellationToken cancellationToken)
    {
        var result = await processes.RunAsync(
            new ProcessSpec(request.Executable, request.Arguments, request.WorkingDirectory, request.Timeout), onOutput, cancellationToken);
        return new AgentRunResult(result.ExitCode, result.TimedOut, result.StartError);
    }
}

/// <summary>
/// The job's output log, <c>&lt;data&gt;/output/&lt;jobId&gt;.log</c> (L2-030). Lines are appended as the agent
/// writes them; slice 062 streams them and slice 069 trims them.
/// </summary>
public sealed class OutputLog(Storage.IAppDataPaths paths)
{
    private readonly Lock _gate = new();

    public string Folder => Path.Combine(paths.DataDirectory, "output");

    public string PathFor(Guid jobId) => Path.Combine(Folder, jobId.ToString("N") + ".log");

    public void Append(Guid jobId, string line)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(PathFor(jobId), line + "\n");
        }
    }

    public string? Read(Guid jobId)
    {
        lock (_gate) return File.Exists(PathFor(jobId)) ? File.ReadAllText(PathFor(jobId)) : null;
    }
}
