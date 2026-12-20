namespace Tutti.Cli;

/// <summary>What <c>tutti</c> exits with (L2-079), so scripts can tell the failures apart.</summary>
public static class ExitCodes
{
    public const int Ok = 0;
    public const int Usage = 2;
    public const int Token = 3;
    public const int Refused = 4;
    public const int Unreachable = 5;
}

/// <summary>Ends a run: <see cref="Exception.Message"/> goes to standard error, and the process exits with <see cref="ExitCode"/>.</summary>
public sealed class CliFailure(int exitCode, string message) : Exception(message)
{
    public int ExitCode { get; } = exitCode;

    public static CliFailure Usage(string message) => new(ExitCodes.Usage, message);
}
