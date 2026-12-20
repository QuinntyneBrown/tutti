namespace Tutti.Node.Jobs;

/// <summary>What kind of program a client is (L2-062): a web app when its token has an allowed web origin, else a command line.</summary>
public enum ClientKind { Cli, Web }

/// <summary>
/// The client program that sent a job (L2-062), as written into <c>JobCreated</c>: the token's ID, its name at that moment and
/// its kind. Every node shows the same, even after the token is renamed or revoked. Jobs from the UI have none.
/// </summary>
public sealed record JobClient(Guid Id, string Name, ClientKind Kind);
