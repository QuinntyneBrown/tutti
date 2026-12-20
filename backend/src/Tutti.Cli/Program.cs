using Tutti.Cli;

// Ctrl+C stops what tutti is doing (L2-080: exit 130), never the job.
using var interrupt = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    interrupt.Cancel();
};
return await TuttiCli.RunAsync(args, CliContext.System() with { Cancel = interrupt.Token });
