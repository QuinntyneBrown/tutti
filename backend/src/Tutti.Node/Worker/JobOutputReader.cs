using System.Text;
using System.Text.Json;
using Tutti.Node.Jobs;
using Tutti.Node.Security;

namespace Tutti.Node.Worker;

/// <summary>What reading the output file gave: the output, or the failure summary that fails the job. <see cref="Reported"/>: the agent said so itself.</summary>
public sealed record OutputRead(JsonElement? Output, string? Failure, bool? FromSummary = null,
    bool Reported = false);

/// <summary>
/// Reads the agent's answer from <c>TUTTI_OUTPUT_FILE</c> after it exits with 0 (L2-065): at most 256 KiB of
/// UTF-8, redacted (L2-048) before it is parsed. Text falls back to the result summary; JSON must parse.
/// </summary>
public static class JobOutputReader
{
    public const string FileName = ".tutti-output";
    public const string EnvironmentVariable = "TUTTI_OUTPUT_FILE";
    public const int MaxBytes = 256 * 1024;

    public const string TooLarge = "The output is larger than 256 KiB";
    public const string Missing = "The agent wrote no output";
    public const string NotJson = "The output is not valid JSON: ";

    private const string Gap = "\n[…]\n";

    /// <summary>At most <see cref="JobWorker.SummaryLength"/> characters. Keeps the cause at the start and the remedy at the end (L2-358).</summary>
    internal static string Bound(string value)
    {
        if (value.Length <= JobWorker.SummaryLength) return value;
        var start = (JobWorker.SummaryLength - Gap.Length) / 2;
        var end = value.Length - (JobWorker.SummaryLength - Gap.Length - start);
        if (char.IsHighSurrogate(value[start - 1])) start--;
        if (char.IsLowSurrogate(value[end])) end++;
        return value[..start] + Gap + value[end..];
    }

    public static string PathIn(string workspace) => Path.Combine(workspace, FileName);

    public static OutputRead Read(string path, OutputFormat format, string? summary, Redactor redactor, bool workflow = false)
    {
        var file = new FileInfo(path);
        if (file.Exists && file.Length > MaxBytes) return new OutputRead(null, TooLarge);
        var text = file.Exists ? File.ReadAllText(path, Encoding.UTF8) : "";

        if (format == OutputFormat.Text)
        {
            if (workflow)
            {
                if (string.IsNullOrWhiteSpace(text)) return new(null, Missing);
                var lines = redactor.Redact(text).Split('\n', 2);
                var evidence = lines.Length == 2 ? lines[1].Trim() : "";
                if (evidence.Length > 0)
                {
                    if (lines[0].Trim() == "TUTTI_OK") return new(JsonSerializer.SerializeToElement(evidence), null);
                    if (lines[0].Trim() == "TUTTI_FAILED") return new(null, Bound(evidence), Reported: true);
                }
                return new(null, Bound("Missing workflow completion evidence. " + redactor.Redact(text).Trim()));
            }
            var content = text.Length > 0 ? redactor.Redact(text) : redactor.RedactOrNull(summary) ?? "";
            // Only the answer file can signal failure. The fallback may contain logs or quoted instructions.
            if (text.Length > 0)
            {
                var answer = content.TrimStart();
                var first = answer.Split('\n', 2)[0].TrimEnd();
                if (first == "TUTTI_FAILED")
                {
                    var reason = answer[first.Length..].Trim();
                    return new(null, reason.Length == 0 ? "The agent reported failure." : Bound(reason), Reported: true);
                }
                var heading = first.Split([' ', '\t'], 2)[0].Trim('*');
                if (heading.TrimEnd('.', ':').Equals("Blocked", StringComparison.OrdinalIgnoreCase)
                    && (heading.EndsWith('.') || heading.EndsWith(':') || first.Trim('*').Equals("Blocked", StringComparison.OrdinalIgnoreCase)))
                    return new(null, Bound(answer), Reported: true);
            }
            return new OutputRead(JsonSerializer.SerializeToElement(content), null, FromSummary: text.Length == 0);
        }

        if (string.IsNullOrWhiteSpace(text)) return new OutputRead(null, Missing);
        try
        {
            using var document = JsonDocument.Parse(redactor.Redact(text));
            if (workflow && document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("failure", out var reason))
                return new(null, reason.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(reason.GetString())
                    ? Bound(reason.GetString()!) : "Workflow generator failed without a reason", Reported: true);
            return new OutputRead(document.RootElement.Clone(), null);
        }
        catch (JsonException ex)
        {
            return new OutputRead(null, NotJson + ex.Message);
        }
    }

    /// <summary>
    /// Clears what an earlier attempt wrote, and keeps the file out of git when the workspace is a checkout, so a
    /// pushed branch never carries it.
    /// </summary>
    public static void Prepare(string workspace)
    {
        var path = PathIn(workspace);
        if (File.Exists(path)) File.Delete(path);
        var git = Path.Combine(workspace, ".git");
        if (!Directory.Exists(git)) return;
        var info = Directory.CreateDirectory(Path.Combine(git, "info"));
        var exclude = Path.Combine(info.FullName, "exclude");
        var existing = File.Exists(exclude) ? File.ReadAllLines(exclude) : [];
        foreach (var entry in new[] { FileName, ArtifactCollector.ExcludePattern }.Except(existing))
            File.AppendAllText(exclude, Environment.NewLine + entry + Environment.NewLine);
    }
}
