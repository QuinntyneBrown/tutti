using Microsoft.Extensions.Logging.Abstractions;
using Tutti.Node.Adapters;
using Tutti.Node.Seams;

namespace Tutti.Integration;

public class ProcessRunnerTests
{
    private static readonly ProcessRunner Runner = new(TimeProvider.System, NullLogger<ProcessRunner>.Instance);

    // L2-028 AC4 with a real process: shell syntax in an argument is passed through literally.
    [IntegrationFact]
    public async Task Arguments_are_not_parsed_by_a_shell()
    {
        var lines = new List<string>();
        var result = await Runner.RunAsync(
            new ProcessSpec("git", ["-c", "core.x=; rm -rf ~ && echo $HOME", "config", "--get", "core.x"], null, TimeSpan.FromSeconds(10)),
            l => { lines.Add(l); return ValueTask.CompletedTask; }, CancellationToken.None);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["; rm -rf ~ && echo $HOME"], lines);
    }

    [IntegrationFact]
    public async Task Missing_executable_reports_a_start_error()
    {
        var result = await Runner.RunAsync(new ProcessSpec("tutti-no-such-tool", [], null, TimeSpan.FromSeconds(5)), null, CancellationToken.None);

        Assert.False(result.Started);
    }
}
