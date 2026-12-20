namespace Tutti.Node.Hosting;

/// <summary>The <c>Tutti:Service</c> settings (L2-041).</summary>
public sealed class ServiceOptions
{
    public const string Section = "Tutti:Service";

    /// <summary>How long a stop waits for running jobs to finish before stopping their agents and requeuing them.</summary>
    public TimeSpan StopGrace { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Windows only: the name of an event that, once set, runs the graceful stop. The Tutti tray starts the node with it,
    /// because a windowless child process cannot be sent Ctrl+C. Not set: the node does not listen.
    /// </summary>
    public string? StopEvent { get; set; }
}
