namespace Tutti.Cli;

/// <summary>
/// What a run of <c>tutti</c> reads and writes: its environment variables, standard streams and working folder, and the
/// HTTP handler it calls Tutti through. <see cref="System"/> is the real process; tests pass their own.
/// </summary>
public sealed record CliContext(
    Func<string, string?> Environment,
    TextReader In,
    TextWriter Out,
    TextWriter Error,
    string WorkingDirectory,
    HttpMessageHandler? Handler = null,
    TimeSpan? RetryDelay = null)
{
    public static CliContext System() => new(
        global::System.Environment.GetEnvironmentVariable, Console.In, Console.Out, Console.Error, global::System.Environment.CurrentDirectory);
}
