using System.Net;

namespace Tutti.Cli.Commands;

/// <summary>
/// <c>tutti cancel &lt;job ID&gt; [--wait]</c> (L2-081): asks Tutti to cancel a job this client sent (L2-067) and prints
/// "Cancelling &lt;job ID&gt;". With <c>--wait</c> it reads the job until it is <c>Cancelled</c>. A finished job is "The job
/// has already finished", and another client's job "No job &lt;job ID&gt; for this token", both exit 4.
/// </summary>
public static class CancelCommand
{
    private static readonly HashSet<string> Options = [.. Connection.Global];
    private static readonly HashSet<string> Flags = ["--wait"];

    public const string AlreadyFinished = "The job has already finished";

    public static async Task<int> RunAsync(IEnumerable<string> args, CliContext context)
    {
        var a = Arguments.Parse(args, "cancel", Options, Flags);
        if (a.Words.Count != 1 || !Guid.TryParse(a.Words[0], out var id))
            throw CliFailure.Usage("Give one job ID: tutti cancel <job ID>. tutti jobs lists them.");
        var (api, _) = Connection.Open(a, context);
        using (api)
        {
            try
            {
                await api.SendAsync(HttpMethod.Post, $"/api/jobs/{id}/cancel", cancel: context.Cancel);
            }
            catch (CliFailure failure) when (failure.Status == HttpStatusCode.NotFound)
            {
                throw new CliFailure(ExitCodes.Refused, NoJob(id));
            }
            catch (CliFailure failure) when (failure.Status == HttpStatusCode.Conflict)
            {
                throw new CliFailure(ExitCodes.Refused, AlreadyFinished);
            }
            await context.Out.WriteLineAsync($"Cancelling {id}");
            if (!a.Has("--wait")) return ExitCodes.Ok;

            // The agent's process tree is stopped on whichever computer runs it; the job is Cancelled once it has.
            var first = context.PollInterval ?? TimeSpan.FromSeconds(1);
            var delay = first;
            try
            {
                while (true)
                {
                    var (job, _) = await api.SendAsync(HttpMethod.Get, $"/api/jobs/{id}", cancel: context.Cancel);
                    switch (job["status"]?.GetValue<string>())
                    {
                        case "Cancelled":
                            return ExitCodes.Ok;
                        case var status when status is "Succeeded" or "Failed":
                            throw new CliFailure(ExitCodes.Refused, $"The job finished as {status} before it could be cancelled");
                    }
                    await Task.Delay(delay, context.Cancel);
                    delay = delay + first > first * 5 ? first * 5 : delay + first;
                }
            }
            catch (OperationCanceledException) when (context.Cancel.IsCancellationRequested)
            {
                await context.Error.WriteLineAsync($"Stopped waiting. Tutti is still cancelling {id}.");
                return WaitCommand.Interrupted;
            }
        }
    }

    public static string NoJob(Guid id) => $"No job {id} for this token";
}
