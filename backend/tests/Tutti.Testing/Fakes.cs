using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Tutti.Node.Seams;

namespace Tutti.Testing;

/// <summary>Blocks real adapters in every assembly that references Tutti.Testing (L2-057 AC1).</summary>
internal static class BlockRealWorld
{
    [ModuleInitializer]
    internal static void Init() => RealWorldGuard.Blocked = true;

    /// <summary>Forces the module initializer to run from a test assembly.</summary>
    internal static void Touch() { }
}

/// <summary>An agent runner that returns a scripted result without starting a process.</summary>
public sealed class FakeAgentRunner : IAgentRunner
{
    public ConcurrentQueue<AgentRunRequest> Evaluations { get; } = new();
    public Func<AgentRunRequest, string>? Evaluate { get; set; }

    /// <summary>When set, replaces <see cref="Evaluate"/>: it writes the decision and output itself, as a real evaluator does.</summary>
    public Func<AgentRunRequest, Func<string, ValueTask>, CancellationToken, Task<AgentRunResult>>? EvaluateStreaming { get; set; }

    public ConcurrentQueue<AgentRunRequest> Runs { get; } = new();

    /// <summary>Called for each run; returns the output lines and the result. Default: prints "done", exits 0.</summary>
    public Func<AgentRunRequest, CancellationToken, Task<(IReadOnlyList<string> Output, AgentRunResult Result)>> Script { get; set; } =
        (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["done"], new AgentRunResult(0, false)));

    /// <summary>When set, replaces <see cref="Script"/> and writes output itself, line by line, as a real agent does.</summary>
    public Func<AgentRunRequest, Func<string, ValueTask>, CancellationToken, Task<AgentRunResult>>? Streaming { get; set; }

    public async Task<AgentRunResult> RunAsync(AgentRunRequest request, Func<string, ValueTask> onOutput, CancellationToken cancellationToken)
    {
        if (request.Environment?.GetValueOrDefault("TUTTI_EVALUATION_FILE") is { } file)
        {
            Evaluations.Enqueue(request);
            if (EvaluateStreaming is { } evaluate) return await evaluate(request, onOutput, cancellationToken);
            var count = int.Parse(request.Environment["TUTTI_CRITERIA_COUNT"]!);
            File.WriteAllText(file, Evaluate?.Invoke(request) ?? System.Text.Json.JsonSerializer.Serialize(
                Enumerable.Range(0, count).Select(criterion => new { criterion, outcome = "pass", evidence = "Verified fixture" })));
            return new AgentRunResult(0, false);
        }
        Runs.Enqueue(request);
        if (Streaming is { } streaming) return await streaming(request, onOutput, cancellationToken);
        var (output, result) = await Script(request, cancellationToken);
        foreach (var line in output) await onOutput(line);
        return result;
    }
}

/// <summary>Records published scopes, and passes them on to the node's hub when there is one.</summary>
public sealed class FakeRealtimeNotifier(Tutti.Node.Realtime.RealtimeHub? hub = null) : IRealtimeNotifier
{
    public ConcurrentQueue<IReadOnlyCollection<string>> Published { get; } = new();

    public void Publish(IReadOnlyCollection<string> scopes)
    {
        Published.Enqueue(scopes);
        hub?.Broadcast(scopes);
    }
}

/// <summary>Workspaces under a temporary folder.</summary>
public sealed class FakeWorkspaceProvider : IWorkspaceProvider
{
    public string Root { get; } = Directory.CreateTempSubdirectory("tutti-ws-").FullName;

    public string? Find(Guid jobId) => Path.Combine(Root, jobId.ToString("N")) is var path && Directory.Exists(path) ? path : null;

    public Task<string> CreateAsync(Guid jobId, CancellationToken cancellationToken) =>
        Task.FromResult(Directory.CreateDirectory(Path.Combine(Root, jobId.ToString("N"))).FullName);

    public Task DeleteAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var path = Path.Combine(Root, jobId.ToString("N"));
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Guid>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>(Directory.EnumerateDirectories(Root)
            .Select(d => Guid.TryParseExact(Path.GetFileName(d), "N", out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty).ToList());
}

/// <summary>Free disk space that a test sets. Default: 100 GiB.</summary>
public sealed class FakeDiskSpace : IDiskSpace
{
    public long FreeBytes { get; set; } = 100L * 1024 * 1024 * 1024;

    long IDiskSpace.FreeBytes(string path) => FreeBytes;
}

/// <summary>Host CPU utilization that a test sets. Default: null (unknown).</summary>
public sealed class FakeCpuSampler : ICpuSampler
{
    public int? Percent { get; set; }

    public int? ReadPercent() => Percent;
}

/// <summary>Secrets kept in memory instead of the OS credential store.</summary>
public sealed class FakeSecretStore : ISecretStore
{
    public ConcurrentDictionary<string, byte[]> Secrets { get; } = new();

    /// <summary>The factory secrets only, without the local session key (090).</summary>
    public IReadOnlyDictionary<string, byte[]> FactorySecrets =>
        Secrets.Where(e => e.Key.StartsWith("factory-", StringComparison.Ordinal)).ToDictionary(e => e.Key, e => e.Value);

    /// <summary>Makes every write fail, as a locked or missing credential store would.</summary>
    public bool FailWrites { get; set; }

    public Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(Secrets.TryGetValue(name, out var v) ? v.ToArray() : null);

    public Task WriteAsync(string name, byte[] secret, CancellationToken cancellationToken)
    {
        if (FailWrites) throw new SecretStoreException("The credential store is locked.");
        Secrets[name] = secret.ToArray();
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        Secrets.TryRemove(name, out _);
        return Task.CompletedTask;
    }
}

/// <summary>A process runner that answers from a script instead of starting processes (ADR-0002).</summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    public ConcurrentQueue<ProcessSpec> Runs { get; } = new();

    /// <summary>The scopes whose leftovers were stopped (L2-353).</summary>
    public ConcurrentQueue<Guid> Stopped { get; } = new();

    public Task StopLeftoversAsync(Guid scope)
    {
        Stopped.Enqueue(scope);
        return Task.CompletedTask;
    }

    /// <summary>Returns the output lines and the result for each run. Default: prints "fake 1.0.0", exits 0.</summary>
    public Func<ProcessSpec, CancellationToken, Task<(IReadOnlyList<string> Output, ProcessResult Result)>> Script { get; set; } =
        (_, _) => Task.FromResult(Exit(0, "fake 1.0.0"));

    public static (IReadOnlyList<string>, ProcessResult) Exit(int code, params string[] output) => (output, new ProcessResult(code, false));

    public static (IReadOnlyList<string>, ProcessResult) TimedOut(params string[] output) => (output, new ProcessResult(-1, true));

    public static (IReadOnlyList<string>, ProcessResult) NotStarted(string error) => ([], new ProcessResult(-1, false, error));

    public async Task<ProcessResult> RunAsync(ProcessSpec spec, Func<string, ValueTask>? onOutput, CancellationToken cancellationToken)
    {
        Runs.Enqueue(spec);
        var (output, result) = await Script(spec, cancellationToken);
        if (onOutput is not null)
            foreach (var line in output) await onOutput(line);
        return result;
    }
}

/// <summary>Network interfaces that a test sets. Default: one Wi-Fi interface on 192.168.1.20.</summary>
/// <summary>Network events the test raises (L2-044).</summary>
public sealed class FakeNetworkEvents : INetworkEvents
{
    public event Action<NetworkEventKind>? Occurred;

    public void Raise(NetworkEventKind kind) => Occurred?.Invoke(kind);
}

public sealed class FakeNetworkInterfaces : INetworkInterfaces
{
    public static NetworkInterfaceInfo WiFi { get; } = new("Wi-Fi", "Intel(R) Wi-Fi 6E AX211 160MHz", "{wifi}", InterfaceKind.Wireless, true, true, System.Net.IPAddress.Parse("192.168.1.20"), 12);

    public List<NetworkInterfaceInfo> Interfaces { get; set; } = [WiFi];

    public IReadOnlyList<NetworkInterfaceInfo> List() => Interfaces.ToList();
}

/// <summary>An environment that starts empty, so tests never find the developer's real tools or tokens.</summary>
public sealed class FakeEnvironment : IProcessEnvironment
{
    public bool IsWindows { get; set; } = OperatingSystem.IsWindows();
    public bool IsMacOS { get; set; } = OperatingSystem.IsMacOS();
    public bool HasDesktop { get; set; } = true;
    public ConcurrentDictionary<string, string> Variables { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? Get(string name) => Variables.TryGetValue(name, out var v) ? v : null;

    public IReadOnlyDictionary<string, string> All() => new Dictionary<string, string>(Variables, StringComparer.OrdinalIgnoreCase);
}

/// <summary>Host names a test has given addresses (L2-073); any other name is not found.</summary>
public sealed class FakeHostResolver : IHostResolver
{
    public System.Collections.Concurrent.ConcurrentDictionary<string, System.Net.IPAddress[]> Names { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyList<System.Net.IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<System.Net.IPAddress>>(Names.TryGetValue(host, out var addresses) ? addresses : []);
}
