using System.Net;

namespace Tutti.Node.Seams;

// L2-057: every external dependency of the node sits behind one of these interfaces,
// so automated tests replace them with in-memory fakes (tests/Tutti.Testing).
// Each interface holds only what the slices built so far need; later slices extend them.

/// <summary>One datagram received from the mesh.</summary>
public readonly record struct ReceivedDatagram(IPEndPoint From, ReadOnlyMemory<byte> Payload);

/// <summary>UDP multicast and unicast between nodes (L1-004).</summary>
public interface IMeshTransport
{
    /// <summary>The unicast endpoint that peers use to reach this node.</summary>
    IPEndPoint LocalEndpoint { get; }

    ValueTask SendMulticastAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default);

    ValueTask SendUnicastAsync(IPEndPoint to, ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default);

    /// <summary>Datagrams from the group and to this node, in arrival order.</summary>
    IAsyncEnumerable<ReceivedDatagram> ReceiveAllAsync(CancellationToken cancellationToken);
}

/// <summary>What to run for one agent invocation (L1-008).</summary>
public sealed record AgentRunRequest(string Executable, IReadOnlyList<string> Arguments, string WorkingDirectory, TimeSpan Timeout);

public sealed record AgentRunResult(int ExitCode, bool TimedOut);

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

    Task DeleteAsync(Guid jobId, CancellationToken cancellationToken);
}

/// <summary>The operating system's credential store, for the factory secret (L1-014).</summary>
public interface ISecretStore
{
    Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken);

    Task WriteAsync(string name, byte[] secret, CancellationToken cancellationToken);

    Task DeleteAsync(string name, CancellationToken cancellationToken);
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
