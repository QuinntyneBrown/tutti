using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Tutti.Acceptance.Support;

/// <summary>A tool server (MCP) at an address of this computer. It has sessions, two pages of tools, and answers calls with a stream of events.</summary>
public sealed class HttpToolServer : IDisposable
{
    private readonly HttpListener _listener;
    private int _sessions;

    public string Address { get; }
    /// <summary>The Authorization header it accepts.</summary>
    public required string Accepts { get; init; }
    /// <summary>Sessions that were opened and not closed.</summary>
    public int Open => _sessions;

    public HttpToolServer()
    {
        for (var tries = 0; ; tries++)
        {
            Address = $"http://127.0.0.1:{Random.Shared.Next(20000, 60000)}/mcp";
            _listener = new(); // one that failed to start is closed
            _listener.Prefixes.Add(Address + "/");
            try { _listener.Start(); break; }
            catch (HttpListenerException) when (tries < 20) { }
        }
        _ = Task.Run(async () =>
        {
            try { while (true) _ = AnswerAsync(await _listener.GetContextAsync()); }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException) { }
        });
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        var (request, response) = (context.Request, context.Response);
        async Task Send(int status, string type = "text/plain", string body = "")
        {
            response.StatusCode = status;
            response.ContentType = type;
            await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
            response.Close();
        }
        if (request.Headers["Authorization"] != Accepts) { await Send(401); return; }
        if (request.HttpMethod == "DELETE") { Interlocked.Decrement(ref _sessions); await Send(204); return; }
        var message = (JsonObject)(await JsonNode.ParseAsync(request.InputStream))!;
        var method = (string?)message["method"];
        if (method != "initialize" && request.Headers["Mcp-Session-Id"] != "session-1") { await Send(404); return; }
        if (message["id"] is not { } id) { await Send(202); return; }
        string Result(JsonObject result) => new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["result"] = result }.ToJsonString();
        JsonArray Tools(params string[] names) => new(names.Select(n => (JsonNode)new JsonObject { ["name"] = n, ["inputSchema"] = new JsonObject { ["type"] = "object" } }).ToArray());
        switch (method)
        {
            case "initialize":
                Interlocked.Increment(ref _sessions);
                response.Headers["Mcp-Session-Id"] = "session-1";
                await Send(200, "application/json", Result(new() { ["protocolVersion"] = "2025-06-18", ["capabilities"] = new JsonObject(), ["instructions"] = "Upload before you publish." }));
                break;
            case "tools/list":
                await Send(200, "application/json", Result((string?)message["params"]?["cursor"] == "2"
                    ? new() { ["tools"] = Tools("create_gallery") } : new() { ["tools"] = Tools("list_sessions", "upload_photo"), ["nextCursor"] = "2" }));
                break;
            default:
                await Send(200, "text/event-stream", "event: message\ndata: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\"}\n\nevent: message\ndata: "
                    + Result(new() { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = $"Uploaded {message["params"]!["arguments"]!["photo"]}" }) }) + "\n\n");
                break;
        }
    }

    public void Dispose() => _listener.Close();
}
