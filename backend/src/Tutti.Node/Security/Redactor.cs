using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Tutti.Node.Seams;

namespace Tutti.Node.Security;

/// <summary>
/// Replaces credentials with <c>[REDACTED]</c> (L2-048): known token formats, and the values of environment
/// variables whose names contain TOKEN, KEY, SECRET or PASSWORD. Applied before output is stored, streamed or
/// summarised, and to every log message.
/// </summary>
public sealed partial class Redactor(IProcessEnvironment environment)
{
    public const string Mask = "[REDACTED]";
    public const int MinSecretLength = 6;

    [GeneratedRegex(
        @"\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{20,}|sk-ant-[A-Za-z0-9_\-]{20,}|sk-(?:proj-)?[A-Za-z0-9_\-]{20,}" +
        @"|(?:AKIA|ASIA)[0-9A-Z]{16}|xox[abposr]-[A-Za-z0-9\-]{10,}|AIza[0-9A-Za-z_\-]{35}|glpat-[A-Za-z0-9_\-]{20,}" +
        @"|eyJ[A-Za-z0-9_\-]{8,}\.eyJ[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]{8,}|tutti_[A-Za-z0-9_\-]{43})" +
        @"|(?<=\b[Bb]earer\s+)[A-Za-z0-9._~+/\-]{16,}=*" +
        @"|-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|$)")]
    private static partial Regex KnownTokens();

    [GeneratedRegex("TOKEN|KEY|SECRET|PASSWORD", RegexOptions.IgnoreCase)]
    private static partial Regex SecretName();

    private volatile string[]? _values;

    private readonly Lock _gate = new();
    private volatile string[] _covered = [];

    /// <summary>
    /// Values to hide whatever their variables are called (L2-289), also as JSON, a URL or base64 writes them. They stay
    /// hidden until Tutti restarts.
    /// </summary>
    public void CoverValues(IEnumerable<string> values)
    {
        lock (_gate)
            _covered = [.. values.SelectMany(Forms).Concat(_covered).Distinct().OrderByDescending(v => v.Length)];

        static IEnumerable<string> Forms(string value) =>
        [
            value, value.Trim(), JsonSerializer.Serialize(value)[1..^1], JsonSerializer.Serialize(value, Relaxed)[1..^1],
            Uri.EscapeDataString(value), System.Net.WebUtility.UrlEncode(value), System.Net.WebUtility.HtmlEncode(value),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(value)),
        ];
    }

    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private volatile (Regex Path, string Mask)[] _paths = [];

    /// <summary>Folders whose place on this computer is private (L2-288), in every way that output writes a path.</summary>
    public void CoverPaths(IEnumerable<(string Path, string Mask)> paths) => _paths = [.. paths.OrderByDescending(p => p.Path.Length).Select(p =>
        (new Regex(Written(p.Path), RegexOptions.CultureInvariant | (OperatingSystem.IsLinux() ? RegexOptions.None : RegexOptions.IgnoreCase)), p.Mask))];

    // One separator can be /, \ or an escaped \, and Git Bash writes D:\ as /d/.
    private static string Written(string path)
    {
        const string separator = @"(?:/|\\+)";
        var parts = path.Split(['/', '\\']);
        var first = parts[0].Length == 2 && parts[0][1] == ':' ? $"(?:{parts[0][0]}:|(?<![A-Za-z0-9])/{parts[0][0]})" : Regex.Escape(parts[0]);
        // macOS resolves these system links when a folder is saved. Jobs can print either spelling.
        if (OperatingSystem.IsMacOS() && parts is ["", "private", "var" or "tmp" or "etc", ..])
        {
            first = $"(?:{separator}private)?";
            parts = parts[1..];
        }
        return first + string.Concat(parts.Skip(1).Select(p => separator + Regex.Escape(p))) + @"(?![\p{L}\p{N}_-])";
    }

    public string MaskPaths(string text)
    {
        foreach (var (path, mask) in _paths) text = path.Replace(text, _ => mask);
        return text;
    }

    /// <summary>Reads the secret-looking environment values again.</summary>
    public void Refresh() =>
        _values = environment.All()
            .Where(e => SecretName().IsMatch(e.Key) && e.Value.Trim().Length >= MinSecretLength)
            .Select(e => e.Value.Trim())
            .Distinct()
            .OrderByDescending(v => v.Length) // longest first, so a value inside another is not left half-masked
            .ToArray();

    public string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (_values is null) Refresh();
        foreach (var value in _covered.Concat(_values!))
            if (text.Contains(value, StringComparison.Ordinal)) text = text.Replace(value, Mask, StringComparison.Ordinal);
        return MaskPaths(KnownTokens().Replace(text, Mask));
    }

    public string? RedactOrNull(string? text) => text is null ? null : Redact(text);

    /// <summary>Masks known token formats without requiring an environment snapshot.</summary>
    internal static string RedactKnownTokens(string text) => string.IsNullOrEmpty(text) ? text : KnownTokens().Replace(text, Mask);
}

/// <summary>Wraps the logger factory so that every message and exception is redacted before any provider sees it (L2-048 AC2).</summary>
public sealed class RedactingLoggerFactory(ILoggerFactory inner, Redactor redactor) : ILoggerFactory
{
    public ILogger CreateLogger(string categoryName) => new RedactingLogger(inner.CreateLogger(categoryName), redactor);

    public void AddProvider(ILoggerProvider provider) => inner.AddProvider(provider);

    public void Dispose() => inner.Dispose();

    /// <summary>Builds the standard factory from the registered providers and wraps it.</summary>
    public static ILoggerFactory Create(IServiceProvider services) =>
        new RedactingLoggerFactory(
            new LoggerFactory(
                services.GetServices<ILoggerProvider>(),
                services.GetRequiredService<IOptionsMonitor<LoggerFilterOptions>>(),
                services.GetService<IOptions<LoggerFactoryOptions>>(),
                services.GetService<IExternalScopeProvider>()),
            services.GetRequiredService<Redactor>());

    private sealed class RedactingLogger(ILogger inner, Redactor redactor) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!inner.IsEnabled(logLevel)) return;
            var message = redactor.Redact(formatter(state, exception));
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? pairs.Select(p => new KeyValuePair<string, object?>(p.Key, p.Value is string s ? redactor.Redact(s) : p.Value)).ToList()
                : [];
            var safe = exception is null ? null : new RedactedException(exception.GetType().FullName ?? "Exception", redactor.Redact(exception.ToString()));
            inner.Log(logLevel, eventId, new RedactedState(message, values), safe, static (s, _) => s.Message);
        }
    }

    private sealed class RedactedState(string message, IReadOnlyList<KeyValuePair<string, object?>> values) : IReadOnlyList<KeyValuePair<string, object?>>
    {
        public string Message => message;
        public KeyValuePair<string, object?> this[int index] => values[index];
        public int Count => values.Count;
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => values.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => message;
    }
}

/// <summary>An exception whose text was redacted; it keeps the original type name.</summary>
public sealed class RedactedException(string originalType, string redactedText) : Exception(redactedText)
{
    public string OriginalType => originalType;

    public override string ToString() => redactedText;
}
