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
          tutti update-status               Check the local version watcher without deploying
          tutti update-check [--force]      Deploy origin/main, interrupting local jobs. --force repeats a deployment.
          tutti submit <prompt>             Send a job; prints its ID.
          tutti submit -                    Read the prompt from standard input.
              --title <title>               Default: the prompt's first line, up to 200 characters
              --tier <tier>                 Model tier: frontier|deep-work|balanced|fast
              --format text|json            The output the agent writes
              --schema <file>               A JSON Schema the json output must match
              --time-limit <time>           Seconds, or a duration such as 10m or 2h
              --key <key>                   An idempotency key: the same key is the same job
              --callback <url>              Tutti calls it when the job ends; the secret is read from TUTTI_CALLBACK_SECRET
              --local-only                  Keep the job on the connected Tutti computer
              --external-only               Run the job on any other eligible factory computer
              --repo <url>[@ref]            The repository to work in
              --wait                        Then wait for it, as tutti wait does
              --follow                      Then follow it, as tutti follow does
          tutti jobs [--status <status>]    Your jobs, newest first: active, done, queued, running, succeeded, failed, cancelled
          tutti wait <job ID>               Wait until the job ends, then print its output
              --pretty                      Indent JSON output
              --quiet                       Don't print status changes on standard error
              --timeout <time>              Stop waiting after it, such as 30s or 10m; the job keeps running
          tutti follow <job ID>             Print the agent's lines as it prints them, then the output, as tutti wait
                                            does; it takes the same options
          tutti cancel <job ID>             Cancel a job you sent
              --wait                        Until it is cancelled
          tutti job-templates               The saved job templates this token may start, with their parameters
          tutti run <job-template>          Start one, by its ID or title; prints the job's ID
              --param <name>=<value>        A parameter's value; repeat it for each one
              --tier <tier>                 Override the template's default model tier: frontier|deep-work|balanced|fast
              --key, --callback             As for tutti submit
              --wait, --follow              Then wait for the job, or follow its output too
          tutti workflows                   The saved workflows this token may start, with their parameters
          tutti start <workflow>            Start one, by its ID or title; prints the run's ID
              --param <name>=<value>        A parameter's value; repeat it for each one
              --tier <tier>                 Override the workflow's default model tier: frontier|deep-work|balanced|fast
              --key, --callback             As for tutti submit
              --wait, --follow              Then wait for the run, or print each step's status too
          tutti wait --run <run ID>         Wait until a run ends, then print it as JSON; so does tutti follow --run
          tutti --version                   The version
          tutti --help                      This help

        Every command takes --url <address> and --cacert <file>: Tutti's certificate authority, PEM or DER, trusted as
        well as the ones this computer trusts. tutti always checks Tutti's certificate and name.

        Environment:
          TUTTI_TOKEN   The client token, from Clients & network in Tutti. Never passed as an argument.
          TUTTI_URL     Tutti's address, if --url is not given. Default: https://tutti.local
          TUTTI_CA_CERT The certificate authority file, if --cacert is not given

        Exit codes: 0 done; 1 the job or run failed; 2 wrong usage; 3 token missing or refused; 4 refused by Tutti; 5 Tutti
        can't be reached, or its certificate is not trusted; 6 it was cancelled; 7 --timeout reached; 130 stopped
        with Ctrl+C. Stopping tutti never cancels anything.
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
                case ["update-status"]:
                    return await WatcherStatus.RunAsync(context);
                case ["update-check"]:
                case ["update-check", "--force"]:
                    return await SourceUpdate.CheckAsync(context, force: args.Length == 2);
                case ["submit", .. var rest]:
                    return await SubmitCommand.RunAsync(rest, context);
                case ["jobs", .. var rest]:
                    return await JobsCommand.RunAsync(rest, context);
                case ["wait", .. var rest]:
                    return await WaitCommand.RunAsync(rest, context);
                case ["cancel", .. var rest]:
                    return await CancelCommand.RunAsync(rest, context);
                case ["follow", .. var rest]:
                    return await FollowCommand.RunAsync(rest, context);
                case ["job-templates", .. var rest]:
                    return await JobTemplatesCommand.RunAsync(rest, context);
                case ["run", .. var rest]:
                    return await RunCommand.RunAsync(rest, context);
                case ["workflows", .. var rest]:
                    return await WorkflowsCommand.RunAsync(rest, context);
                case ["start", .. var rest]:
                    return await StartCommand.RunAsync(rest, context);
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

    private static readonly string[] Commands = ["submit", "jobs", "wait", "cancel", "follow", "job-templates", "run", "workflows", "start"];

    /// <summary>Options every command takes (<c>--url</c>, <c>--cacert</c>) before the command move after it; null if none lead.</summary>
    private static string[]? Leading(string[] args)
    {
        var leading = new List<string>();
        var i = 0;
        while (i < args.Length)
        {
            var name = args[i].Split('=', 2)[0];
            if (!Connection.Global.Contains(name)) break;
            if (args[i].Contains('=')) leading.Add(args[i++]);
            else if (i + 1 < args.Length)
            {
                leading.Add(args[i]);
                leading.Add(args[i + 1]);
                i += 2;
            }
            else break;
        }
        if (leading.Count == 0 || i >= args.Length || !Commands.Contains(args[i])) return null;
        return [args[i], .. leading, .. args[(i + 1)..]];
    }
}
