using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Node.Adapters;
using Tutti.Node.Seams;

namespace Tutti.Node.Tools;

/// <summary>The real tool servers: a program of this computer, or an address (L2-290 AC1).</summary>
public sealed class ToolTransport(IProcessEnvironment environment, ToolProcesses processes) : IToolTransport
{
    public async Task<IToolChannel> OpenAsync(ToolTarget target, CancellationToken ct)
    {
        await Task.CompletedTask;
        return target.Address is { } address ? new HttpToolChannel(address, target.SignIn) : ProcessToolChannel.Start(target, environment, processes);
    }
}

/// <summary>A server that runs as a process, one JSON message per line on its input and output.</summary>
internal sealed class ProcessToolChannel : IToolChannel
{
    private static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(2);
    private readonly Process _process;
    private readonly ToolProcesses _noted;
    private readonly int _id;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonObject>> _waiting = new();
    private readonly SemaphoreSlim _writing = new(1, 1);
    private readonly Task _reading;
    private volatile bool _over;

    private ProcessToolChannel(Process process, ToolProcesses noted)
    {
        (_process, _noted, _id) = (process, noted, process.Id);
        _reading = Task.Run(ReadAsync);
        _ = Task.Run(async () => { try { while (await process.StandardError.ReadLineAsync() is not null) { } } catch (Exception ex) when (ex is IOException or ObjectDisposedException) { } });
    }

    public static ProcessToolChannel Start(ToolTarget target, IProcessEnvironment environment, ToolProcesses processes)
    {
        RealWorldGuard.Check($"a tool server ({target.Name})");
        var info = ProcessRunner.StartInfo(new ProcessSpec(Resolve(target.Command[0], environment), [.. target.Command.Skip(1)], processes.Folder, null,
            target.SignIn.ToDictionary(v => v.Key, v => (string?)v.Value)));
        (info.StandardInputEncoding, info.StandardOutputEncoding) = (new UTF8Encoding(false), new UTF8Encoding(false));
        var process = new Process { StartInfo = info };
        try { process.Start(); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            process.Dispose();
            throw new ToolServerException("Its program can't be started. Check that it is installed, and enter its whole path.");
        }
        try { processes.Started(process.Id, process.StartTime); }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { } // it has already ended
        return new(process, processes);
    }

    // Many servers start with npx or uvx, which are scripts on Windows; starting one needs its whole name.
    private static string Resolve(string program, IProcessEnvironment environment)
    {
        if (!OperatingSystem.IsWindows() || Path.IsPathFullyQualified(program) || Path.HasExtension(program)) return program;
        foreach (var folder in (environment.Get("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            foreach (var extension in new[] { ".exe", ".cmd", ".com", ".bat" })
                if (File.Exists(Path.Combine(folder, program + extension))) return Path.Combine(folder, program + extension);
        return program;
    }

    public async Task<JsonObject> RequestAsync(JsonObject request, CancellationToken ct)
    {
        var id = request["id"]!.GetValue<long>();
        var answer = _waiting[id] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_over) throw Stopped();
        try
        {
            await SendAsync(request, ct);
            return await answer.Task.WaitAsync(ct);
        }
        catch (OperationCanceledException) when (!_over)
        {
            _ = NotifyAsync(new() { ["jsonrpc"] = "2.0", ["method"] = "notifications/cancelled", ["params"] = new JsonObject { ["requestId"] = id } }, CancellationToken.None)
                .ContinueWith(t => t.Exception, TaskScheduler.Default);
            throw;
        }
        finally { _waiting.TryRemove(id, out _); }
    }

    public Task NotifyAsync(JsonObject notification, CancellationToken ct) => SendAsync(notification, ct);

    private async Task SendAsync(JsonObject message, CancellationToken ct)
    {
        await _writing.WaitAsync(ct);
        try
        {
            await _process.StandardInput.WriteAsync((message.ToJsonString() + "\n").AsMemory(), ct);
            await _process.StandardInput.FlushAsync(ct);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { throw Stopped(); }
        finally { _writing.Release(); }
    }

    private static ToolServerException Stopped() => new("Its program stopped.");

    private async Task ReadAsync()
    {
        try
        {
            while (await _process.StandardOutput.ReadLineAsync() is { } line)
            {
                JsonObject? message;
                try { message = JsonNode.Parse(line) as JsonObject; }
                catch (JsonException) { continue; } // some servers print a greeting
                if (message is null) continue;
                if (message["method"] is not null)
                {
                    // The server can ask too. Tutti offers it nothing but an answer.
                    if (message["id"] is { } asked)
                        await SendAsync((string?)message["method"] == "ping"
                            ? new() { ["jsonrpc"] = "2.0", ["id"] = asked.DeepClone(), ["result"] = new JsonObject() }
                            : new() { ["jsonrpc"] = "2.0", ["id"] = asked.DeepClone(), ["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Method not found" } }, CancellationToken.None);
                }
                else if (message["id"] is JsonValue value && value.TryGetValue<long>(out var id) && _waiting.TryGetValue(id, out var answer)) answer.TrySetResult(message);
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or ToolServerException or InvalidOperationException) { }
        _over = true;
        foreach (var answer in _waiting.Values) answer.TrySetException(Stopped());
    }

    /// <summary>Closes its input, which tells a server to stop, and ends the whole process tree if it doesn't (L2-290 AC7).</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            // A script's children would outlive it, so on Windows the tree goes at once while it can still be found.
            if (OperatingSystem.IsWindows() && Path.GetExtension(_process.StartInfo.FileName).ToLowerInvariant() is ".cmd" or ".bat") _process.Kill(entireProcessTree: true);
            _process.StandardInput.Close();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception) { }
        try
        {
            using var grace = new CancellationTokenSource(StopGrace);
            try { await _process.WaitForExitAsync(grace.Token); }
            catch (OperationCanceledException) { _process.Kill(entireProcessTree: true); }
            await _reading.WaitAsync(StopGrace);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or TimeoutException or AggregateException) { }
        _noted.Ended(_id);
        _process.Dispose();
    }
}

/// <summary>A server at an address: each message is a POST, answered with JSON or with a stream of events.</summary>
internal sealed class HttpToolChannel : IToolChannel
{
    private const long MaxAnswer = 32 * 1024 * 1024;
    private readonly HttpClient _http;
    private readonly Uri _address;
    private string? _session;
    private bool _started;

    public HttpToolChannel(Uri address, IReadOnlyDictionary<string, string> signIn)
    {
        if (!address.IsLoopback) RealWorldGuard.Check("tool servers on other computers");
        _address = address;
        // A redirect could carry the sign-in to another place.
        _http = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(15) })
        {
            Timeout = Timeout.InfiniteTimeSpan,
            MaxResponseContentBufferSize = MaxAnswer,
        };
        _http.DefaultRequestHeaders.Authorization = Authorization(signIn);
    }

    /// <summary>One value is a token. A user name and a password are sent as a pair.</summary>
    internal static AuthenticationHeaderValue? Authorization(IReadOnlyDictionary<string, string> signIn)
    {
        if (signIn.Count == 0) return null;
        if (signIn.Count == 1) return new("Bearer", signIn.Values.Single());
        var user = signIn.Keys.Where(k => k.EndsWith("USER") || k.EndsWith("USERNAME") || k.EndsWith("EMAIL") || k.EndsWith("LOGIN")).ToArray();
        if (signIn.Count != 2 || user.Length != 1) throw new ToolServerException("Its sign-in needs one value, a token, or two: a variable that ends in USER and one for the password.");
        return new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{signIn[user[0]]}:{signIn.Single(v => v.Key != user[0]).Value}")));
    }

    public async Task<JsonObject> RequestAsync(JsonObject request, CancellationToken ct)
    {
        using var response = await PostAsync(request, ct);
        if (response.Headers.TryGetValues("Mcp-Session-Id", out var session)) _session = session.First();
        _started = true;
        if (response.Content.Headers.ContentType?.MediaType != "text/event-stream")
            return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject ?? throw new FormatException();
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(ct));
        var data = new StringBuilder();
        long read = 0;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if ((read += line.Length) > MaxAnswer) throw new ToolServerException("Its answer is too large.");
            if (line.StartsWith("data:", StringComparison.Ordinal)) { data.Append(line.AsSpan(5).TrimStart()).Append('\n'); continue; }
            if (line.Length > 0 || data.Length == 0) continue;
            var message = JsonNode.Parse(data.ToString()) as JsonObject;
            data.Clear();
            if (message?["method"] is null && message?["id"]?.ToJsonString() == request["id"]!.ToJsonString()) return message;
        }
        throw new ToolServerException("It ended the connection without an answer.");
    }

    public async Task NotifyAsync(JsonObject notification, CancellationToken ct) => (await PostAsync(notification, ct)).Dispose();

    private async Task<HttpResponseMessage> PostAsync(JsonObject message, CancellationToken ct)
    {
        using var post = new HttpRequestMessage(HttpMethod.Post, _address) { Content = new StringContent(message.ToJsonString(), Encoding.UTF8, "application/json") };
        post.Headers.Accept.ParseAdd("application/json");
        post.Headers.Accept.ParseAdd("text/event-stream");
        if (_session is not null) post.Headers.Add("Mcp-Session-Id", _session);
        if (_started) post.Headers.Add("MCP-Protocol-Version", ToolConnection.ProtocolVersion);
        var response = await _http.SendAsync(post, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.IsSuccessStatusCode) return response;
        using (response)
            throw new ToolServerException(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? $"It refused the sign-in ({(int)response.StatusCode})." : $"It answered with status {(int)response.StatusCode}.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_session is not null)
            try
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                using var delete = new HttpRequestMessage(HttpMethod.Delete, _address);
                delete.Headers.Add("Mcp-Session-Id", _session);
                (await _http.SendAsync(delete, limit.Token)).Dispose();
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException) { }
        _http.Dispose();
    }
}
