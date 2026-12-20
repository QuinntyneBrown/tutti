using System.Text;
using System.Text.Json;
using Tutti.Node.Storage;

namespace Tutti.Node.Observability;

/// <summary>Settings for the node's own logs (<c>Tutti:Logging</c>, L2-053).</summary>
public sealed class LogOptions
{
    public const string Section = "Tutti:Logging";

    /// <summary>Write <c>logs/tutti-yyyyMMdd.jsonl</c> in the data folder. On by default.</summary>
    public bool File { get; set; } = true;

    /// <summary>
    /// <c>json</c>: the console gets the same JSON lines as the file; <c>text</c>: the usual console format; <c>auto</c>
    /// (default): JSON when the output is redirected, as under systemd, launchd or a log collector, text in a terminal.
    /// </summary>
    public string Console { get; set; } = "auto";

    /// <summary>Days a log file is kept after its day ends.</summary>
    public int RetentionDays { get; set; } = 14;

    public bool JsonConsole(bool outputRedirected) =>
        Console.Equals("json", StringComparison.OrdinalIgnoreCase) || (Console.Equals("auto", StringComparison.OrdinalIgnoreCase) && outputRedirected);
}

/// <summary>
/// Structured JSON logs, one object per line (L2-053 AC1): <c>timestamp</c> (UTC), <c>level</c>, <c>category</c>,
/// <c>message</c>, <c>nodeId</c> once storage has loaded the identity, <c>jobId</c> and <c>peerId</c> where the message or
/// a scope carries one, <c>exception</c>, and the other values under <c>properties</c>. The file rolls at midnight UTC and
/// files older than <see cref="LogOptions.RetentionDays"/> are deleted. It sits behind <c>RedactingLoggerFactory</c>, so
/// what it receives is already redacted (L2-052).
/// </summary>
public sealed class JsonLogProvider(LogOptions options, IAppDataPaths paths, CurrentNode current, TimeProvider time, TextWriter? console)
    : ILoggerProvider, ISupportExternalScope
{
    private static readonly Dictionary<string, string> Promoted = new(StringComparer.Ordinal)
    {
        ["JobId"] = "jobId", ["PeerId"] = "peerId", ["Peer"] = "peerId",
    };

    private readonly object _gate = new();
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();
    private StreamWriter? _file;
    private DateOnly _day;
    private bool _disposed;

    public string Folder => Path.Combine(paths.DataDirectory, "logs");

    public ILogger CreateLogger(string categoryName) => new JsonLogger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    private void Write(string category, LogLevel level, EventId eventId, string message, IEnumerable<KeyValuePair<string, object?>> values, Exception? exception)
    {
        var now = time.GetUtcNow();
        var promoted = new Dictionary<string, string>();
        var properties = new Dictionary<string, object?>();
        void Take(KeyValuePair<string, object?> pair)
        {
            if (pair.Key == "{OriginalFormat}" || pair.Value is null) return;
            if (Promoted.TryGetValue(pair.Key, out var field)) promoted.TryAdd(field, Convert.ToString(pair.Value, System.Globalization.CultureInfo.InvariantCulture)!);
            else properties.TryAdd(pair.Key, pair.Value);
        }
        foreach (var pair in values) Take(pair);
        _scopes.ForEachScope((scope, _) => { if (scope is IEnumerable<KeyValuePair<string, object?>> pairs) foreach (var pair in pairs) Take(pair); }, (object?)null);

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("timestamp", now.UtcDateTime.ToString("O"));
            json.WriteString("level", level.ToString());
            json.WriteString("category", category);
            json.WriteString("message", message);
            if (current.Identity is { } identity) json.WriteString("nodeId", identity.NodeId.ToString());
            foreach (var (field, value) in promoted) json.WriteString(field, value);
            if (eventId.Id != 0) json.WriteNumber("eventId", eventId.Id);
            if (exception is not null) json.WriteString("exception", exception.ToString());
            if (properties.Count > 0)
            {
                json.WriteStartObject("properties");
                foreach (var (key, value) in properties)
                {
                    switch (value)
                    {
                        case bool b: json.WriteBoolean(key, b); break;
                        case int or long or double or float or decimal: json.WriteNumber(key, Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture)); break;
                        case IFormattable f: json.WriteString(key, f.ToString(null, System.Globalization.CultureInfo.InvariantCulture)); break;
                        default: json.WriteString(key, value.ToString()); break;
                    }
                }
                json.WriteEndObject();
            }
            json.WriteEndObject();
        }
        var line = Encoding.UTF8.GetString(buffer.ToArray());

        lock (_gate)
        {
            if (_disposed) return;
            console?.WriteLine(line);
            if (!options.File) return;
            try
            {
                var day = DateOnly.FromDateTime(now.UtcDateTime);
                if (_file is null || day != _day) Roll(day);
                _file!.WriteLine(line);
            }
            catch (IOException) { _file = null; } // a full or vanished disk must not stop the node; the next line tries again
            catch (UnauthorizedAccessException) { _file = null; }
        }
    }

    private void Roll(DateOnly day)
    {
        _file?.Dispose();
        Directory.CreateDirectory(Folder);
        _day = day;
        _file = new StreamWriter(new FileStream(Path.Combine(Folder, $"tutti-{day:yyyyMMdd}.jsonl"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };
        var oldest = day.AddDays(-options.RetentionDays);
        foreach (var file in Directory.EnumerateFiles(Folder, "tutti-*.jsonl"))
        {
            var stamp = Path.GetFileNameWithoutExtension(file)["tutti-".Length..];
            if (DateOnly.TryParseExact(stamp, "yyyyMMdd", out var date) && date < oldest)
                try { System.IO.File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _file?.Dispose();
            _file = null;
        }
    }

    private sealed class JsonLogger(JsonLogProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => provider._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            provider.Write(category, logLevel, eventId, formatter(state, exception),
                state as IEnumerable<KeyValuePair<string, object?>> ?? [], exception);
        }
    }
}
