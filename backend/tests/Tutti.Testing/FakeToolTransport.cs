using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Tutti.Node.Tools;

namespace Tutti.Testing;

/// <summary>
/// Tool servers that would run as programs, in memory: one that starts with "missing" can't start, and one that starts
/// with "silent" never answers. A server at an address on this computer is real, so that tests cover the protocol.
/// </summary>
public sealed class FakeToolTransport(ToolTransport real) : IToolTransport
{
    public ConcurrentQueue<ToolTarget> Opened { get; } = new();
    public ConcurrentQueue<(string Server, string Tool)> Called { get; } = new();
    /// <summary>The programs that are running now.</summary>
    public int Running;

    /// <summary>What a tool answers. Default: "ok".</summary>
    public Func<string, JsonObject?, CancellationToken, Task<string>> Answer { get; set; } = (_, _, _) => Task.FromResult("ok");

    public Task<IToolChannel> OpenAsync(ToolTarget target, CancellationToken ct)
    {
        if (target.Address is not null) return real.OpenAsync(target, ct);
        Opened.Enqueue(target);
        if (target.Command[0] == "missing") throw new ToolServerException("Its program can't be started. Check that it is installed, and enter its whole path.");
        Interlocked.Increment(ref Running);
        return Task.FromResult<IToolChannel>(new Channel(this, target));
    }

    private sealed class Channel(FakeToolTransport owner, ToolTarget target) : IToolChannel
    {
        public async Task<JsonObject> RequestAsync(JsonObject request, CancellationToken ct)
        {
            if (target.Command[0] == "silent") await Task.Delay(Timeout.Infinite, ct);
            var parameters = request["params"] as JsonObject;
            if ((string?)request["method"] == "tools/call") owner.Called.Enqueue((target.Name, (string)parameters!["name"]!));
            JsonObject result = (string?)request["method"] switch
            {
                "initialize" => new() { ["protocolVersion"] = ToolConnection.ProtocolVersion, ["capabilities"] = new JsonObject() },
                "tools/list" => new() { ["tools"] = new JsonArray(new[] { "list_sessions", "upload_photo" }.Select(n => (JsonNode)new JsonObject { ["name"] = n, ["inputSchema"] = new JsonObject { ["type"] = "object" } }).ToArray()) },
                _ => new() { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = await owner.Answer((string)parameters!["name"]!, parameters["arguments"] as JsonObject, ct) }) },
            };
            return new() { ["jsonrpc"] = "2.0", ["id"] = request["id"]!.DeepClone(), ["result"] = result };
        }

        public Task NotifyAsync(JsonObject notification, CancellationToken ct) => Task.CompletedTask;

        public ValueTask DisposeAsync()
        {
            Interlocked.Decrement(ref owner.Running);
            return ValueTask.CompletedTask;
        }
    }
}
