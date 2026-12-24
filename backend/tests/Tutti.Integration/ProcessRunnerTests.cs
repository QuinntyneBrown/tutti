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

    // L2-028 AC12. Force a child to drain a full output pipe before reading its own input.
    [IntegrationFact]
    public async Task Large_pipe_preserves_bytes_and_pumps_output_before_EOF()
    {
        var text = string.Concat(Enumerable.Repeat("a \"b\" \\\\ {prompt}\r\n✓🏀\n", 12000)) + "last";
        var expected = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text));
        var lines = new List<string>();
        const string echo = """
            process.stdout.write('o'.repeat(256 * 1024) + '\n', () => {
              process.stderr.write('e'.repeat(256 * 1024) + '\n', () => {
                const data = [];
                process.stdin.on('data', chunk => data.push(chunk));
                process.stdin.on('end', () => console.log(Buffer.concat(data).toString('base64')));
              });
            });
            """;
        var result = await Runner.RunAsync(new ProcessSpec("node", ["-e", echo], null, TimeSpan.FromSeconds(12), StandardInput: text),
            value => { lines.Add(value); return ValueTask.CompletedTask; }, CancellationToken.None);
        Assert.True(result.Started, result.StartError);
        Assert.False(result.TimedOut);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(3, lines.Count);
        Assert.Contains(expected, lines);
    }

    [IntegrationFact]
    public async Task An_unread_pipe_cannot_block_the_timeout_or_cancellation()
    {
        foreach (var cancel in new[] { false, true })
        {
            var delay = TimeSpan.FromMilliseconds(600);
            using var stop = new CancellationTokenSource();
            if (cancel) stop.CancelAfter(delay);
            var result = await Runner.RunAsync(new ProcessSpec("node", ["-e", "setTimeout(() => {}, 30000)"], null,
                cancel ? TimeSpan.FromSeconds(25) : delay, StandardInput: new string('x', 4_000_000)), null, stop.Token)
                .WaitAsync(TimeSpan.FromSeconds(12));
            Assert.True(result.Started, result.StartError);
            Assert.Equal(!cancel, result.TimedOut);
        }
    }

    // L2-263 AC1: null timeout runs a process to completion without a timer and still honours cancellation.
    [IntegrationFact]
    public async Task Null_timeout_runs_to_completion_and_honours_cancellation()
    {
        var completed = await Runner.RunAsync(new ProcessSpec("node", ["-e", "console.log('ok')"], null, null), null, CancellationToken.None);
        Assert.True(completed.Started, completed.StartError);
        Assert.False(completed.TimedOut);
        Assert.Equal(0, completed.ExitCode);

        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var cancelled = await Runner.RunAsync(new ProcessSpec("node", ["-e", "setTimeout(() => {}, 30000)"], null, null), null, stop.Token)
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(cancelled.Started, cancelled.StartError);
        Assert.False(cancelled.TimedOut);
    }

    [IntegrationFact]
    public async Task A_closed_pipe_cannot_pass_for_successful_delivery()
    {
        var result = await Runner.RunAsync(new ProcessSpec("node", ["-e", "process.exit(0)"], null, TimeSpan.FromSeconds(8),
            StandardInput: new string('x', 4_000_000)), null, CancellationToken.None);
        Assert.True(result.Started, result.StartError);
        Assert.False(result.TimedOut);
        Assert.NotEqual(0, result.ExitCode);
    }
}
