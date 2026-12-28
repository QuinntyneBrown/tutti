using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Tutti.Node.Agents;

/// <summary>
/// What is known about a job's run from its agent's own events (L2-272). A null field is one the agent doesn't report:
/// it is unavailable, never zero. Travels on the job's heartbeats and final event.
/// </summary>
[method: JsonConstructor]
public sealed partial record AgentRun(string Agent)
{
    /// <summary>The last calls of the job's tool servers, oldest first, and how many there were (L2-290).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<ToolCall>? Tools { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int ToolCalls { get; init; }

    public const int MaxDoing = 200;

    /// <summary>The concrete model name resolved for this run, when known (L2-312).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Model { get; init; }
    /// <summary>Whether the agent reports events, so silence means something (L2-273).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Structured { get; init; }
    /// <summary>The agent's own session, which it can resume.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Session { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateTimeOffset? ActiveAt { get; init; }
    /// <summary>The command or tool that is running now.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Doing { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Turns { get; init; }
    /// <summary>Every input token, cached ones included.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public long? InputTokens { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public long? OutputTokens { get; init; }
    /// <summary>The agent's own estimate, in US dollars. Not a bill.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? CostUsd { get; init; }

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9_-]{0,99}$")]
    private static partial Regex SessionId();

    /// <summary>A session ID that is safe to give back to the agent as an argument.</summary>
    public static bool IsSession(string? id) => id is not null && SessionId().IsMatch(id);

    /// <summary>Peer input is never trusted (L2-046).</summary>
    [JsonIgnore]
    public bool IsValid => Agent is { Length: > 0 and <= 64 } && Model is null or { Length: <= 128 } && (Session is null || IsSession(Session)) && Doing is null or { Length: <= MaxDoing }
        && ToolCalls >= 0 && (Tools is null || Tools.Count <= ToolCall.Max && Tools.All(t => t is { IsValid: true }))
        && Turns is null or >= 0 && InputTokens is null or >= 0 && OutputTokens is null or >= 0 && CostUsd is null or >= 0;
}

/// <summary>One call of a tool: only its name, never what was sent or came back (L2-290 AC5).</summary>
public sealed record ToolCall(string Server, string Tool, DateTimeOffset At)
{
    public const int Max = 20;
    private const int MaxName = 80;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Failed { get; init; }
    [JsonIgnore] public bool IsValid => Server is { Length: > 0 and <= MaxName } && Tool is { Length: > 0 and <= MaxName };
    public static string Short(string name) => name.Length <= MaxName ? name : name[..(MaxName - 1)] + "…";
}

/// <summary>What an agent's session has used since it began, over all of its runs.</summary>
public sealed record SessionTotals(long InputTokens, long OutputTokens, decimal CostUsd);

/// <summary>One readable line of an agent's output. <see cref="Said"/> is false for tool activity, which never counts as its answer.</summary>
public readonly record struct AgentLine(string Text, bool Said = true);

/// <summary>
/// Turns one run's event lines into readable text and keeps what they report (L2-272). A line that isn't an event this
/// version knows stays as it is, so a new CLI version costs readability, never output.
/// </summary>
public sealed class AgentEvents
{
    private const int FailedToolLines = 20;

    private readonly bool _codex;
    private readonly List<(string Id, string Label)> _tools = [];
    private readonly Dictionary<string, (long In, long Out)> _messages = [];
    private string? _lastText;

    private readonly Func<string, string> _redact;

    private AgentEvents(bool codex, Func<string, string> redact) => (_codex, _redact) = (codex, redact);

    /// <summary>Null when the profile prints plain text: another agent, or the owner's own arguments.</summary>
    /// <param name="redact">Applied to each decoded text whole, before it is split or shortened: half a secret isn't recognised.</param>
    /// <param name="before">For a resumed session (L2-274): what it had used already, which the agent counts again.</param>
    public static AgentEvents? For(AgentProfile profile, Func<string, string> redact, SessionTotals before) =>
        For(profile, redact) is { } events ? events.Since(before) : null;

    public static AgentEvents? For(AgentProfile profile, Func<string, string> redact) =>
        profile.ArgumentTemplate == AgentProfile.Claude.ArgumentTemplate ? new(codex: false, redact)
        : profile.ArgumentTemplate == AgentProfile.Codex.ArgumentTemplate ? new(codex: true, redact) : null;

    private SessionTotals _before = new(0, 0, 0);
    private AgentEvents Since(SessionTotals before) { _before = before; return this; }

    /// <summary>What the session has used in all, once the agent has said so.</summary>
    public SessionTotals? Totals { get; private set; }

    private void Total(long input, long output, decimal? cost)
    {
        Totals = new(input, output, cost ?? 0);
        // A total below the earlier one started again from zero.
        (InputTokens, OutputTokens) = (input >= _before.InputTokens ? input - _before.InputTokens : input,
            output >= _before.OutputTokens ? output - _before.OutputTokens : output);
        if (cost is { } c) CostUsd = c >= _before.CostUsd ? c - _before.CostUsd : c;
    }

    /// <summary>Whether an event has been read, so the agent really reports them.</summary>
    public bool Seen { get; private set; }
    public string? Session { get; private set; }
    public int? Turns { get; private set; }
    public long? InputTokens { get; private set; }
    public long? OutputTokens { get; private set; }
    public decimal? CostUsd { get; private set; }
    /// <summary>The agent's last message, which is its answer.</summary>
    public string? Answer { get; private set; }
    /// <summary>When a rejected request may be tried again.</summary>
    public DateTimeOffset? LimitResetsAt { get; private set; }
    /// <summary>The last tool that started and hasn't ended.</summary>
    public string? Doing => _tools.Count > 0 ? _tools[^1].Label : null;
    /// <summary>False when the last line only said that the agent or its tool is still there.</summary>
    public bool Progressed { get; private set; }

    public IReadOnlyList<AgentLine> Read(string raw)
    {
        Progressed = true;
        if (!raw.StartsWith('{')) return [new(raw)];
        try
        {
            using var document = JsonDocument.Parse(raw);
            var e = document.RootElement;
            if (Text(e, "type") is not { } type) return [new(raw)];
            var lines = new List<AgentLine>();
            if (!(_codex ? ReadCodex(e, type, lines) : ReadClaude(e, type, lines))) return [new(raw)];
            Seen = true;
            return lines;
        }
        // An event whose fields aren't what this version expects.
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            return [new(raw)];
        }
    }

    private bool ReadClaude(JsonElement e, string type, List<AgentLine> lines)
    {
        switch (type)
        {
            case "assistant":
            {
                var message = e.GetProperty("message");
                var main = Text(e, "parent_tool_use_id") is null;
                if (main && Text(message, "id") is { } id && message.TryGetProperty("usage", out var used))
                {
                    _messages[id] = (Number(used, "input_tokens") + Number(used, "cache_read_input_tokens") + Number(used, "cache_creation_input_tokens"),
                        Number(used, "output_tokens"));
                    Turns = _messages.Count;
                    (InputTokens, OutputTokens) = (_messages.Values.Sum(m => m.In), _messages.Values.Sum(m => m.Out));
                }
                foreach (var block in message.GetProperty("content").EnumerateArray())
                    switch (Text(block, "type"))
                    {
                        case "text" when main: Say(Text(block, "text"), lines); break;
                        case "tool_use":
                            var (label, line) = ClaudeTool(Text(block, "name") ?? "tool", block);
                            Start(Text(block, "id"), label);
                            lines.Add(new(line, false));
                            break;
                    }
                return true;
            }
            case "user":
                if (e.GetProperty("message").TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                    foreach (var block in content.EnumerateArray())
                        if (Text(block, "type") == "tool_result")
                        {
                            End(Text(block, "tool_use_id"));
                            if (block.TryGetProperty("is_error", out var bad) && bad.ValueKind == JsonValueKind.True) Failed(ResultText(block), lines);
                        }
                return true;
            case "result":
                _tools.Clear();
                if (e.TryGetProperty("num_turns", out var turns)) Turns = turns.GetInt32();
                decimal? cost = e.TryGetProperty("total_cost_usd", out var usd) ? usd.GetDecimal() : null;
                // Per model, because the plain usage leaves subagents out.
                if (e.TryGetProperty("modelUsage", out var models) && models.EnumerateObject().Any())
                    Total(models.EnumerateObject().Sum(m => Number(m.Value, "inputTokens")
                        + Number(m.Value, "cacheReadInputTokens") + Number(m.Value, "cacheCreationInputTokens")),
                        models.EnumerateObject().Sum(m => Number(m.Value, "outputTokens")), cost);
                else if (cost is not null) CostUsd = cost;
                if (Text(e, "result") is { Length: > 0 } answer)
                {
                    if (answer != _lastText) Say(answer, lines);
                    Answer = answer;
                }
                if (e.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array)
                    foreach (var error in errors.EnumerateArray()) Say(error.GetString(), lines);
                return true;
            case "rate_limit_event":
                var info = e.GetProperty("rate_limit_info");
                LimitResetsAt = Text(info, "status") == "rejected" && info.TryGetProperty("resetsAt", out var resets)
                    ? DateTimeOffset.FromUnixTimeSeconds((long)resets.GetDouble()) : null;
                return true;
            case "system":
                if (Text(e, "subtype") == "init" && Text(e, "session_id") is { } session && AgentRun.IsSession(session)) Session = session;
                return true;
            // A tool that hangs still reports these.
            case "tool_progress" or "keep_alive":
                Progressed = false;
                return true;
            case "stream_event" or "auth_status" or "tool_use_summary" or "prompt_suggestion" or "conversation_reset" or "active_goal"
                or "control_request" or "control_response" or "control_cancel_request":
                return true;
            default: return false;
        }
    }

    private (string Label, string Line) ClaudeTool(string name, JsonElement block)
    {
        block.TryGetProperty("input", out var input);
        if (name == "Bash" && Text(input, "command") is { } command) return (Short(command), "$ " + Short(command));
        var about = new[] { "description", "file_path", "path", "pattern", "url", "query" }.Select(k => Text(input, k)).FirstOrDefault(v => v is not null);
        var label = Short(about is null ? name : $"{name} {about}");
        return (label, "› " + label);
    }

    private static string ResultText(JsonElement block) => !block.TryGetProperty("content", out var content) ? ""
        : content.ValueKind == JsonValueKind.String ? content.GetString()!
        : string.Join('\n', content.EnumerateArray().Select(c => Text(c, "text")).OfType<string>());

    private bool ReadCodex(JsonElement e, string type, List<AgentLine> lines)
    {
        switch (type)
        {
            case "thread.started":
                if (Text(e, "thread_id") is { } thread && AgentRun.IsSession(thread)) Session = thread;
                return true;
            case "turn.started" or "item.updated": return true;
            case "turn.completed":
                _tools.Clear();
                Turns = (Turns ?? 0) + 1;
                if (e.TryGetProperty("usage", out var used)) // cached tokens are part of the input
                    Total((InputTokens ?? 0) + Number(used, "input_tokens"), (OutputTokens ?? 0) + Number(used, "output_tokens"), null);
                return true;
            case "turn.failed":
                _tools.Clear();
                Say(Text(e.GetProperty("error"), "message"), lines);
                return true;
            case "error":
                Say(Text(e, "message"), lines);
                return true;
            case "item.started" or "item.completed":
            {
                var item = e.GetProperty("item");
                var done = type == "item.completed";
                var id = Text(item, "id");
                var kind = Text(item, "type");
                switch (kind)
                {
                    case "agent_message" when done:
                        Say(Text(item, "text"), lines);
                        Answer = Text(item, "text") ?? Answer;
                        return true;
                    case "error" when done:
                        Say(Text(item, "message"), lines);
                        return true;
                    case "file_change" when done:
                        foreach (var change in item.GetProperty("changes").EnumerateArray())
                            lines.Add(new("› " + Short($"{Text(change, "kind") switch { "add" => "Added", "delete" => "Deleted", _ => "Edited" }} {Text(change, "path")}"), false));
                        return true;
                    case "command_execution" or "mcp_tool_call" or "tool_call" or "collab_tool_call" or "web_search":
                        var label = Short(kind switch
                        {
                            "command_execution" => Text(item, "command"),
                            "mcp_tool_call" => $"{Text(item, "server")} {Text(item, "tool")}",
                            "web_search" => $"Search {Text(item, "query")}",
                            _ => Text(item, "tool"),
                        } ?? "tool");
                        if (!done || !End(id)) lines.Add(new((kind == "command_execution" ? "$ " : "› ") + label, false));
                        if (!done) Start(id, label);
                        else if (Text(item, "status") == "failed")
                        {
                            Failed(Text(item, "aggregated_output") ?? (item.TryGetProperty("error", out var error) ? Text(error, "message") : null), lines);
                            if (item.TryGetProperty("exit_code", out var code) && code.ValueKind == JsonValueKind.Number) lines.Add(new($"Exit code {code.GetInt32()}", false));
                        }
                        return true;
                    default: return true; // reasoning, plans and other items without a line of their own
                }
            }
            default: return false;
        }
    }

    private void Say(string? text, List<AgentLine> lines)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        _lastText = text;
        lines.AddRange(Split(text).Select(l => new AgentLine(l)));
    }

    /// <summary>The end of what a failed tool printed: the owner needs it, the agent's answer must not contain it.</summary>
    private void Failed(string? text, List<AgentLine> lines)
    {
        if (!string.IsNullOrWhiteSpace(text)) lines.AddRange(Split(text).TakeLast(FailedToolLines).Select(l => new AgentLine(l, false)));
    }

    private void Start(string? id, string label)
    {
        if (id is not null) _tools.Add((id, label));
    }

    private bool End(string? id) => _tools.RemoveAll(t => t.Id == id) > 0;

    private IEnumerable<string> Split(string text) => _redact(text).TrimEnd().ReplaceLineEndings("\n").Split('\n');

    private string Short(string text)
    {
        var line = Split(text.Trim()).First();
        return line.Length <= AgentRun.MaxDoing ? line : line[..(AgentRun.MaxDoing - 1)] + "…";
    }

    private static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : 0;
}
