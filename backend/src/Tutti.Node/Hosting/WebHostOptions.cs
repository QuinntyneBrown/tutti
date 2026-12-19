namespace Tutti.Node.Hosting;

/// <summary>Settings under <c>Tutti:Web</c> for the local web host (L2-042).</summary>
public sealed class WebHostOptions
{
    public const string Section = "Tutti:Web";
    public const int DefaultPort = 7700;

    /// <summary>TCP port on 127.0.0.1 and [::1]. Default 7700.</summary>
    public int Port { get; set; } = DefaultPort;

    /// <summary>Folder holding the Angular build. Default: the content root's <c>wwwroot</c>.</summary>
    public string? Root { get; set; }
}
