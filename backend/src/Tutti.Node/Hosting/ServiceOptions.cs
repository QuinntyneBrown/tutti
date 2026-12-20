namespace Tutti.Node.Hosting;

/// <summary>The <c>Tutti:Service</c> settings (L2-041).</summary>
public sealed class ServiceOptions
{
    public const string Section = "Tutti:Service";

    /// <summary>How long a stop waits for running jobs to finish before stopping their agents and requeuing them.</summary>
    public TimeSpan StopGrace { get; set; } = TimeSpan.FromSeconds(30);
}
