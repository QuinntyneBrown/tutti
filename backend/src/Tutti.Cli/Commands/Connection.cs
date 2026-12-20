namespace Tutti.Cli.Commands;

/// <summary>
/// Where and as whom a command calls Tutti (L2-079): the address from <c>--url</c>, else <c>TUTTI_URL</c>, else
/// https://tutti.local, and the token from <c>TUTTI_TOKEN</c> only.
/// </summary>
public static class Connection
{
    public const string DefaultAddress = "https://tutti.local";

    public const string NoToken =
        "TUTTI_TOKEN is not set. Create a client in Tutti, under Clients & network, then export TUTTI_TOKEN=<token>.";

    public static (TuttiApi Api, Uri Address) Open(Arguments a, CliContext context)
    {
        var fromEnvironment = context.Environment("TUTTI_URL");
        var text = a["--url"] ?? (string.IsNullOrWhiteSpace(fromEnvironment) ? DefaultAddress : fromEnvironment.Trim());
        if (!Uri.TryCreate(text.TrimEnd('/') + "/", UriKind.Absolute, out var address) || address.Scheme is not ("https" or "http"))
            throw CliFailure.Usage($"{text} is not an address. Give one like https://tutti.local or https://quinns-mac.local:7443.");
        var token = context.Environment("TUTTI_TOKEN");
        if (string.IsNullOrWhiteSpace(token)) throw new CliFailure(ExitCodes.Token, NoToken);
        return (new TuttiApi(address, token.Trim(), context), address);
    }
}
