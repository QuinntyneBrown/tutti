using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Tutti.Node.Agents;
using Tutti.Node.Security;

namespace Tutti.Node.Tools;

/// <summary>
/// The tool servers of one attempt (L2-290). Tutti is connected to them; the agent only gets an address of Tutti and a
/// token that ends with the attempt. So no agent sees a sign-in, and every call passes here, whichever agent makes it.
/// </summary>
public sealed class ToolSession(IReadOnlyDictionary<string, ToolConnection> servers, Redactor redactor, TimeProvider time, Action<ToolSession> ended) : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly List<ToolCall> _calls = [];
    private readonly CancellationTokenSource _end = new();
    private int _count;

    public string Token { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    public IReadOnlyDictionary<string, ToolConnection> Servers => servers;

    /// <summary>The latest calls, oldest first, and how many there were in all.</summary>
    public (IReadOnlyList<ToolCall> Latest, int Count) Calls { get { lock (_gate) return ([.. _calls], _count); } }

    /// <summary>Answers a message from the agent. Null for one that needs no answer.</summary>
    public async Task<JsonObject?> AnswerAsync(ToolConnection server, JsonObject message, CancellationToken ct)
    {
        if (message["id"] is not { } id) return null;
        var parameters = message["params"] as JsonObject ?? [];
        var answer = (string?)message["method"] switch
        {
            "initialize" => Result(new JsonObject(server.Instructions is { } text ? [KeyValuePair.Create("instructions", (JsonNode?)text)] : [])
            {
                ["protocolVersion"] = (string?)parameters["protocolVersion"] is "2025-03-26" or "2025-11-25" ? (string?)parameters["protocolVersion"] : ToolConnection.ProtocolVersion,
                ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                ["serverInfo"] = new JsonObject { ["name"] = server.Name, ["version"] = "1" },
            }),
            "ping" => Result([]),
            "tools/list" => Result(new JsonObject { ["tools"] = server.Tools.DeepClone() }),
            "tools/call" => await CallAsync(server, (JsonObject)parameters.DeepClone(), ct),
            _ => Error(-32601, "Method not found"),
        };
        var response = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone() };
        if (answer["error"] is { } error) response["error"] = error.DeepClone();
        else response["result"] = answer["result"]?.DeepClone() ?? new JsonObject();
        return response;
    }

    private async Task<JsonObject> CallAsync(ToolConnection server, JsonObject parameters, CancellationToken ct)
    {
        if ((string?)parameters["name"] is not { } tool || !server.ToolNames.Contains(tool)) return Error(-32602, "Unknown tool");
        var at = time.GetUtcNow();
        using var either = CancellationTokenSource.CreateLinkedTokenSource(ct, _end.Token);
        var answer = await server.CallAsync(parameters, either.Token);
        var failed = answer["error"] is not null || answer["result"]?["isError"]?.GetValueKind() == System.Text.Json.JsonValueKind.True;
        lock (_gate)
        {
            // Only names: what a tool was given can hold a client's details (L2-290 AC5).
            _calls.Add(new(ToolCall.Short(server.Name), ToolCall.Short(redactor.Redact(tool)), at) { Failed = failed });
            if (_calls.Count > ToolCall.Max) _calls.RemoveAt(0);
            _count++;
        }
        return answer;
    }

    private static JsonObject Result(JsonObject result) => new() { ["result"] = result };
    private static JsonObject Error(int code, string text) => new() { ["error"] = new JsonObject { ["code"] = code, ["message"] = text } };

    public async ValueTask DisposeAsync()
    {
        ended(this);
        await _end.CancelAsync();
        await Task.WhenAll(servers.Values.Select(s => s.DisposeAsync().AsTask()));
    }
}

/// <summary>The sessions of running attempts, by token.</summary>
public sealed class ToolSessions(IToolTransport transport, Redactor redactor, TimeProvider time)
{
    private readonly ConcurrentDictionary<string, ToolSession> _open = new();

    public ToolSession? Find(string token) =>
        _open.Values.FirstOrDefault(s => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(s.Token), Encoding.UTF8.GetBytes(token)));

    /// <summary>Connects to every server, or to none and says which one failed.</summary>
    public async Task<ToolSession> OpenAsync(IReadOnlyList<(string Key, ToolTarget Target)> targets, CancellationToken ct)
    {
        var servers = new Dictionary<string, ToolConnection>();
        try
        {
            foreach (var (key, target) in targets)
                try { servers[key] = await ConnectAsync(target, ct); }
                catch (ToolServerException ex) { throw new ToolServerException($"The tool server {target.Name} can't be used. {ex.Message}"); }
            var session = new ToolSession(servers, redactor, time, s => _open.TryRemove(s.Token, out _));
            _open[session.Token] = session;
            return session;
        }
        catch
        {
            foreach (var server in servers.Values) await server.DisposeAsync();
            throw;
        }
    }

    public async Task<ToolConnection> ConnectAsync(ToolTarget target, CancellationToken ct)
    {
        try { return await ToolConnection.OpenAsync(transport, target, time, ct); }
        catch (ToolServerException ex) { throw new ToolServerException(redactor.Redact(ex.Message)); }
        catch (Exception ex) when (ex is IOException or HttpRequestException) { throw new ToolServerException("It can't be reached."); }
    }
}
