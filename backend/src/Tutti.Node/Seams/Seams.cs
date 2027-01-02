using System.Net;

namespace Tutti.Node.Seams;

// L2-057: every external dependency of the node sits behind one of these interfaces,
// so automated tests replace them with in-memory fakes (tests/Tutti.Testing).
// Each interface holds only what the slices built so far need; later slices extend them.

/// <summary>One datagram received from the mesh.</summary>
public readonly record struct ReceivedDatagram(IPEndPoint From, ReadOnlyMemory<byte> Payload, bool ViaGroup = false);

/// <summary>UDP multicast and unicast between nodes (L1-004).</summary>
public interface IMeshTransport
{
    /// <summary>The unicast endpoint that peers use to reach this node.</summary>
    IPEndPoint LocalEndpoint { get; }

    ValueTask SendMulticastAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default);

    ValueTask SendUnicastAsync(IPEndPoint to, ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default);

    /// <summary>Datagrams from the group and to this node, in arrival order.</summary>
    IAsyncEnumerable<ReceivedDatagram> ReceiveAllAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Closes the sockets and opens them again on <paramref name="interfaces"/>, joining the group on each, after an
    /// address change or a wake from sleep (L2-044). Datagrams keep arriving through <see cref="ReceiveAllAsync"/>.
    /// </summary>
    void Rebind(IReadOnlyList<Mesh.ChosenInterface> interfaces) { }
}

public enum NetworkEventKind { AddressChanged, Resumed }

/// <summary>Network address changes and wake-from-sleep (L2-044).</summary>
public interface INetworkEvents
{
    event Action<NetworkEventKind>? Occurred;
}

public enum InterfaceKind { Ethernet, Wireless, Tunnel, Loopback, Other }

/// <summary>One network interface as the mesh sees it (L2-010).</summary>
public sealed record NetworkInterfaceInfo(
    string Name,
    string Description,
    string Id,
    InterfaceKind Kind,
    bool IsUp,
    bool SupportsMulticast,
    IPAddress? IPv4,
    int Index = 0)
{
    public bool IsLoopback => Kind == InterfaceKind.Loopback;
}

/// <summary>The operating system's network interfaces (L2-010).</summary>
public interface INetworkInterfaces
{
    IReadOnlyList<NetworkInterfaceInfo> List();
}

/// <summary>What to run for one agent invocation (L1-008).</summary>
public sealed record AgentRunRequest(string Executable, IReadOnlyList<string> Arguments, string WorkingDirectory, TimeSpan? Timeout,
    IReadOnlyDictionary<string, string?>? Environment = null, string? StandardInput = null)
{
    /// <summary>Told the process's ID and start time once it runs.</summary>
    public Action<int, DateTimeOffset>? Started { get; init; }

    /// <summary>The job that the run belongs to; what it leaves running is stopped when it ends (L2-353).</summary>
    public Guid? Scope { get; init; }
}

public sealed record AgentRunResult(int ExitCode, bool TimedOut, string? StartError = null);

/// <summary>Starts the local agent CLI and streams its output.</summary>
public interface IAgentRunner
{
    Task<AgentRunResult> RunAsync(AgentRunRequest request, Func<string, ValueTask> onOutput, CancellationToken cancellationToken);
}

/// <summary>Tells connected UIs which scopes of state changed (L1-011).</summary>
public interface IRealtimeNotifier
{
    void Publish(IReadOnlyCollection<string> scopes);
}

/// <summary>Creates and removes a job's isolated folder (L1-008).</summary>
public interface IWorkspaceProvider
{
    Task<string> CreateAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>The job's folder from an earlier run, or null (L2-274).</summary>
    string? Find(Guid jobId);

    /// <summary>Whether no other program keeps the folder, or what is beside it, from being moved (L2-353). Waits a moment for a release.</summary>
    Task<bool> IsFreeAsync(string path, CancellationToken cancellationToken) => Task.FromResult(true);

    Task DeleteAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>The jobs that currently have a workspace.</summary>
    Task<IReadOnlyList<Guid>> ListAsync(CancellationToken cancellationToken);
}

/// <summary>Free space on the disk that holds a folder (L2-029 clean-up).</summary>
public interface IDiskSpace
{
    long FreeBytes(string path);
}

/// <summary>Current host CPU utilization as a whole percentage (0–100), or null when unavailable (L2-039 AC6).</summary>
public interface ICpuSampler
{
    int? ReadPercent();
}

/// <summary>Keeps the computer from going to sleep when it is idle; the display may still turn off (L2-280).</summary>
public interface ISleepBlocker
{
    /// <summary>Holds sleep until <see cref="Release"/>; calling it again is harmless. False when this computer can't.</summary>
    bool Hold();

    void Release();
}

/// <summary>Whether the computer runs on its battery, and the charge in percent when it has one.</summary>
public readonly record struct PowerReading(bool OnBattery, int? Charge);

public interface IPowerSource
{
    PowerReading Read();
}

/// <summary>The credential store could not read, write or delete a secret.</summary>
public sealed class SecretStoreException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The operating system's credential store, for the factory secret (L1-014).</summary>
public interface ISecretStore
{
    Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken);

    Task WriteAsync(string name, byte[] secret, CancellationToken cancellationToken);

    Task DeleteAsync(string name, CancellationToken cancellationToken);
}

/// <summary>One child process to start: an executable and its arguments, passed as a list and never through a shell.</summary>
public sealed record ProcessSpec(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory,
    TimeSpan? Timeout,
    IReadOnlyDictionary<string, string?>? Environment = null, string? StandardInput = null)
{
    /// <summary>Told the process's ID and start time once it runs.</summary>
    public Action<int, DateTimeOffset>? OnStarted { get; init; }

    /// <summary>The job that the process works for. When set, everything it started and left running is stopped once it ends (L2-353).</summary>
    public Guid? Scope { get; init; }
}

/// <summary>How a process ended. <see cref="StartError"/> is set when it could not be started at all.</summary>
public sealed record ProcessResult(int ExitCode, bool TimedOut, string? StartError = null)
{
    public bool Started => StartError is null;
}

/// <summary>
/// Starts child processes: agent CLIs and git (ADR-0002). Output lines (stdout and stderr) go to
/// <c>onOutput</c>; on timeout or cancellation the whole process tree is stopped.
/// </summary>
public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(ProcessSpec spec, Func<string, ValueTask>? onOutput, CancellationToken cancellationToken);

    /// <summary>
    /// Stops a process, with its children, that an earlier run of this node started and left behind (L2-274). The start time
    /// tells it from another process that got the same ID since. False when it still runs.
    /// </summary>
    Task<bool> StopLeftoverAsync(int processId, DateTimeOffset startedAt) => Task.FromResult(true);

    /// <summary>Stops what runs with this <see cref="ProcessSpec.Scope"/> left behind when the node crashed (L2-353).</summary>
    Task StopLeftoversAsync(Guid scope) => Task.CompletedTask;
}

/// <summary>The node process's environment variables (L2-028 resolution, L2-048 redaction).</summary>
public interface IProcessEnvironment
{
    bool IsWindows { get; }

    bool IsMacOS { get; }

    /// <summary>Whether a window that this process opens can be seen (L2-307). False for a Windows task that started before sign-in.</summary>
    bool HasDesktop { get; }

    string? Get(string name);

    IReadOnlyDictionary<string, string> All();
}

/// <summary>Looks up the addresses of a callback's host name (L2-073), at the moment it is sent.</summary>
public interface IHostResolver
{
    /// <summary>The name's addresses; empty when it is not found.</summary>
    Task<IReadOnlyList<System.Net.IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken);
}

/// <summary>One callback request: the address, the address it was checked to resolve to, the JSON body and the headers.</summary>
public sealed record CallbackPost(Uri Url, System.Net.IPAddress Address, byte[] Body, IReadOnlyDictionary<string, string> Headers, TimeSpan Timeout);

/// <summary>Why a callback got no answer: the connection was refused, nothing came back in time, or it failed otherwise.</summary>
public enum CallbackFailure { Refused, NoAnswer, Failed }

/// <summary>What came back: the HTTP status, or why there was none, and how long it took.</summary>
public sealed record CallbackAnswer(int? Status, CallbackFailure? Failure, TimeSpan Elapsed);

/// <summary>
/// Posts a callback (L2-073) to the address it names, connecting only to <see cref="CallbackPost.Address"/>, which
/// was checked; it never follows a redirect, and gives up after <see cref="CallbackPost.Timeout"/>.
/// </summary>
public interface ICallbackTransport
{
    Task<CallbackAnswer> PostAsync(CallbackPost post, CancellationToken cancellationToken);
}

/// <summary>
/// Real adapters (processes, sockets, credential stores) call <see cref="Check"/> before touching
/// the outside world. Test assemblies set <see cref="Blocked"/>, so a test that reaches a real
/// adapter fails instead of starting a process or opening a socket (L2-057 AC1).
/// </summary>
public static class RealWorldGuard
{
    public static bool Blocked { get; set; }

    public static void Check(string what)
    {
        if (Blocked) throw new InvalidOperationException($"Tests must not use {what}; register a fake from Tutti.Testing instead.");
    }
}
