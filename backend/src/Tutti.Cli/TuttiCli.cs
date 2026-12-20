using System.Reflection;
using Tutti.Cli.Commands;

namespace Tutti.Cli;

/// <summary>The <c>tutti</c> command: reads the command word and hands the rest to it (L2-079).</summary>
public static class TuttiCli
{
    public static string Version { get; } =
        typeof(TuttiCli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    public const string Help = """
        tutti — send jobs to Tutti from a terminal or a script.

        Usage:
          tutti submit <prompt>             Send a job; prints its ID.
          tutti submit -                    Read the prompt from standard input.
              --kind <kind>                 spec, design, implement, test, review or custom (default custom)
              --title <title>               Default: the prompt's first line, up to 200 characters
              --format text|json            The output the agent writes
              --schema <file>               A JSON Schema the json output must match
              --time-limit <time>           Seconds, or a duration such as 10m or 2h
              --key <key>                   An idempotency key: the same key is the same job
              --callback <url>              Tutti calls it when the job ends; the secret is read from TUTTI_CALLBACK_SECRET
              --repo <url>[@ref]            The repository to work in
              --wait                        Then wait for it, as tutti wait does
          tutti jobs [--status <status>]    Your jobs, newest first: active, done, queued, running, succeeded, failed, cancelled
          tutti wait <job ID>               Wait until the job ends, then print its output
              --pretty                      Indent JSON output
              --quiet                       Don't print status changes on standard error
              --timeout <time>              Stop waiting after it, such as 30s or 10m; the job keeps running
          tutti cancel <job ID>             Cancel a job you sent
              --wait                        Until it is cancelled
          tutti --version                   The version
          tutti --help                      This help

        Every command takes --url <address>.

        Environment:
          TUTTI_TOKEN   The client token, from Clients & network in Tutti. Never passed as an argument.
          TUTTI_URL     Tutti's address, if --url is not given. Default: https://tutti.local

        Exit codes: 0 done; 1 the job failed; 2 wrong usage; 3 token missing or refused; 4 refused by Tutti; 5 Tutti
        can't be reached, or its certificate is not trusted; 6 the job was cancelled; 7 --timeout reached; 130 stopped
        with Ctrl+C. Stopping tutti never cancels the job.
        """;

    public static async Task<int> RunAsync(string[] args, CliContext context)
    {
        try
        {
            switch (args)
            {
                case [] :
                    await context.Error.WriteLineAsync(Help);
                    return ExitCodes.Usage;
                case ["--help" or "-h" or "help", ..]:
                    await context.Out.WriteLineAsync(Help);
                    return ExitCodes.Ok;
                case ["--version" or "-v" or "version"]:
                    await context.Out.WriteLineAsync(Version);
                    return ExitCodes.Ok;
                case ["submit", .. var rest]:
                    return await SubmitCommand.RunAsync(rest, context);
                case ["jobs", .. var rest]:
                    return await JobsCommand.RunAsync(rest, context);
                case ["wait", .. var rest]:
                    return await WaitCommand.RunAsync(rest, context);
                case ["cancel", .. var rest]:
                    return await CancelCommand.RunAsync(rest, context);
                default:
                    // Options may come first: tutti --url <address> submit "…".
                    if (Leading(args) is { } reordered) return await RunAsync(reordered, context);
                    throw CliFailure.Usage($"tutti has no command {args[0]}. Run tutti --help to see them.");
            }
        }
        catch (CliFailure failure)
        {
            await context.Error.WriteLineAsync(failure.Message);
            return failure.ExitCode;
        }
    }

    /// <summary><c>--url &lt;address&gt;</c> before the command moves after it, or null.</summary>
    private static string[]? Leading(string[] args)
    {
        if (args is ["--url", var value, var command, .. var rest] && command is "submit" or "jobs" or "wait" or "cancel") return [command, "--url", value, .. rest];
        if (args is [var single, var command2, .. var rest2] && single.StartsWith("--url=", StringComparison.Ordinal) && command2 is "submit" or "jobs" or "wait" or "cancel")
            return [command2, single, .. rest2];
        return null;
    }
}
