using System.Text.Json.Nodes;

namespace Tutti.Node.Tools;

/// <summary>Where a tool server is, with what it needs to sign in. Only in memory: it holds the values of a sign-in.</summary>
public sealed record ToolTarget(string Name, Uri? Address, IReadOnlyList<string> Command, IReadOnlyDictionary<string, string> SignIn);

/// <summary>A tool server that can't be used. The message is for the owner, and names no address or value.</summary>
public sealed class ToolServerException(string message) : Exception(message);

/// <summary>Messages to and from one tool server (ADR-0002): a process, or an address.</summary>
public interface IToolChannel : IAsyncDisposable
{
    /// <summary>Sends a JSON-RPC request and returns the whole response, which has a result or an error.</summary>
    Task<JsonObject> RequestAsync(JsonObject request, CancellationToken ct);

    Task NotifyAsync(JsonObject notification, CancellationToken ct);
}

public interface IToolTransport
{
    Task<IToolChannel> OpenAsync(ToolTarget target, CancellationToken ct);
}

/// <summary>A tool server that answered, and the tools it has (L2-290), over the Model Context Protocol.</summary>
public sealed class ToolConnection : IAsyncDisposable
{
    public const string ProtocolVersion = "2025-06-18";
    /// <summary>For a server to start, sign in and list its tools.</summary>
    public static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(30);
    /// <summary>For one tool call.</summary>
    public static readonly TimeSpan CallLimit = TimeSpan.FromMinutes(10);
    public const int MaxTools = 256;

    private readonly IToolChannel _channel;
    private readonly TimeProvider _time;
    private long _next;

    private ToolConnection(string name, IToolChannel channel, TimeProvider time) => (Name, _channel, _time) = (name, channel, time);

    public string Name { get; }
    public JsonArray Tools { get; } = [];
    public string? Instructions { get; private set; }
    public IEnumerable<string> ToolNames => Tools.Select(t => (string?)t?["name"]).OfType<string>();

    public static async Task<ToolConnection> OpenAsync(IToolTransport transport, ToolTarget target, TimeProvider time, CancellationToken ct)
    {
        using var limit = new CancellationTokenSource(StartLimit, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, ct);
        IToolChannel? channel = null;
        try
        {
            channel = await transport.OpenAsync(target, either.Token);
            var connection = new ToolConnection(target.Name, channel, time);
            await connection.StartAsync(either.Token);
            return connection;
        }
        catch (Exception ex)
        {
            if (channel is not null) await channel.DisposeAsync();
            if (ex is OperationCanceledException && !ct.IsCancellationRequested) throw new ToolServerException($"It did not answer within {StartLimit.TotalSeconds:0} seconds.");
            if (ex is InvalidOperationException or System.Text.Json.JsonException or FormatException) throw new ToolServerException("Its answer is not one of a tool server (MCP).");
            throw;
        }
    }

    private async Task StartAsync(CancellationToken ct)
    {
        var hello = await AskAsync("initialize", new JsonObject
        {
            ["protocolVersion"] = ProtocolVersion,
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "tutti", ["version"] = "1" },
        }, ct);
        Instructions = (string?)hello["instructions"];
        await _channel.NotifyAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" }, ct);
        string? cursor = null;
        do
        {
            var page = await AskAsync("tools/list", cursor is null ? [] : new JsonObject { ["cursor"] = cursor }, ct);
            foreach (var tool in page["tools"]?.AsArray() ?? [])
                if (Tools.Count < MaxTools && tool is JsonObject && (string?)tool["name"] is { Length: > 0 }) Tools.Add(tool.DeepClone());
            cursor = (string?)page["nextCursor"];
        } while (cursor is not null && Tools.Count < MaxTools);
        if (Tools.Count == 0) throw new ToolServerException("It has no tools.");
    }

    private async Task<JsonObject> AskAsync(string method, JsonObject parameters, CancellationToken ct)
    {
        var answer = await _channel.RequestAsync(Request(method, parameters), ct);
        return answer["result"] as JsonObject
            ?? throw new ToolServerException(answer["error"] is null ? "Its answer is not one of a tool server (MCP)." : "It refused to start.");
    }

    private JsonObject Request(string method, JsonObject parameters) =>
        new() { ["jsonrpc"] = "2.0", ["id"] = Interlocked.Increment(ref _next), ["method"] = method, ["params"] = parameters };

    /// <summary>Calls a tool for an agent, and returns the server's result or error as it is.</summary>
    public async Task<JsonObject> CallAsync(JsonObject parameters, CancellationToken ct)
    {
        using var limit = new CancellationTokenSource(CallLimit, _time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, ct);
        parameters.Remove("_meta"); // the agent's own bookkeeping, such as where to send progress
        try { return await _channel.RequestAsync(Request("tools/call", parameters), either.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Failure("The tool did not answer in time."); }
        catch (Exception ex) when (ex is ToolServerException or IOException or HttpRequestException or ObjectDisposedException)
        {
            return Failure(ex is ToolServerException ? ex.Message : "The tool server stopped.");
        }
    }

    // The model reads an error result, and can go on without the tool.
    private static JsonObject Failure(string text) => new()
    {
        ["result"] = new JsonObject { ["isError"] = true, ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }) },
    };

    public ValueTask DisposeAsync() => _channel.DisposeAsync();
}
