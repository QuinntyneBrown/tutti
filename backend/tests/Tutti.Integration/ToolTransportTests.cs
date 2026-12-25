// Traces to: L2-290 AC1, AC4 and AC7
using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Tutti.Node.Adapters;
using Tutti.Node.Storage;
using Tutti.Node.Tools;

namespace Tutti.Integration;

/// <summary>Real tool servers that run as programs.</summary>
public sealed class ToolTransportTests : IDisposable
{
    private const string Server = """
        const say = m => process.stdout.write(JSON.stringify(m) + '\n');
        console.log('Studio tools 1.0');
        let text = '';
        process.stdin.on('data', d => { text += d; let i; while ((i = text.indexOf('\n')) >= 0) { answer(JSON.parse(text.slice(0, i))); text = text.slice(i + 1); } });
        if (process.env.STAY) setInterval(() => {}, 1000);
        function answer(m) {
          if (m.id === undefined) return;
          const result = m.method === 'initialize' ? { protocolVersion: '2025-06-18', capabilities: { tools: {} } }
            : m.method === 'tools/list' ? { tools: [{ name: 'who', inputSchema: { type: 'object' } }] }
            : { content: [{ type: 'text', text: `${process.env.STUDIO_USER} ü ${process.pid}` }] };
          say({ jsonrpc: '2.0', id: m.id, result });
        }
        """;

    private readonly string _data = Directory.CreateTempSubdirectory("tutti-tools-").FullName;
    private readonly ProcessRunner _runner = new(TimeProvider.System, NullLogger<ProcessRunner>.Instance);

    public void Dispose() { try { Directory.Delete(_data, recursive: true); } catch (IOException) { } }

    private ToolProcesses Processes() => new(new AppDataPaths(_data), _runner, NullLogger<ToolProcesses>.Instance);

    private ToolTransport Transport() => new(new SystemEnvironment(), Processes());

    private ToolTarget Target(params (string, string)[] values)
    {
        var script = Path.Combine(_data, "server.js");
        File.WriteAllText(script, Server);
        return new("Studio", null, ["node", script], values.ToDictionary(v => v.Item1, v => v.Item2));
    }

    private static async Task<int> CallAsync(ToolConnection connection, string user)
    {
        var text = (string)(await connection.CallAsync(new() { ["name"] = "who" }, CancellationToken.None))["result"]!["content"]![0]!["text"]!;
        Assert.StartsWith($"{user} ü ", text);
        return int.Parse(text.Split(' ')[^1]);
    }

    private static bool Runs(int id) { try { using var p = Process.GetProcessById(id); return !p.HasExited; } catch (ArgumentException) { return false; } }

    [IntegrationTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_program_gets_the_sign_in_and_stops_when_it_is_closed(bool stubborn)
    {
        var target = Target([("STUDIO_USER", "owner"), .. stubborn ? new[] { ("STAY", "1") } : []]);
        var connection = await ToolConnection.OpenAsync(Transport(), target, TimeProvider.System, CancellationToken.None);
        Assert.Equal(["who"], connection.ToolNames);
        var id = await CallAsync(connection, "owner");
        Assert.True(Runs(id));
        Assert.Single(Directory.GetFiles(Path.Combine(_data, "tool-processes")));
        await connection.DisposeAsync();
        Assert.False(Runs(id));
        Assert.Empty(Directory.GetFiles(Path.Combine(_data, "tool-processes")));
    }

    [IntegrationFact]
    public async Task The_next_start_stops_a_program_that_a_crash_left_behind()
    {
        var connection = await ToolConnection.OpenAsync(Transport(), Target(("STUDIO_USER", "owner"), ("STAY", "1")), TimeProvider.System, CancellationToken.None);
        var id = await CallAsync(connection, "owner");
        await Processes().StartAsync(CancellationToken.None);
        Assert.False(Runs(id));
        Assert.Empty(Directory.GetFiles(Path.Combine(_data, "tool-processes")));
        var after = await connection.CallAsync(new() { ["name"] = "who" }, CancellationToken.None);
        Assert.True((bool)after["result"]!["isError"]!);
        await connection.DisposeAsync();
    }

    [IntegrationTheory]
    [InlineData("tutti-no-such-server", "can't be started")]
    [InlineData("node", "stopped")]
    public async Task A_program_that_does_not_start_or_ends_gives_a_reason(string program, string reason)
    {
        var target = new ToolTarget("Studio", null, program == "node" ? ["node", "-e", "process.exit(3)"] : [program], new Dictionary<string, string>());
        var error = await Assert.ThrowsAsync<ToolServerException>(() => ToolConnection.OpenAsync(Transport(), target, TimeProvider.System, CancellationToken.None));
        Assert.Contains(reason, error.Message);
    }
}
