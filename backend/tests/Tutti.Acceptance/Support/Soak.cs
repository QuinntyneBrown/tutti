namespace Tutti.Acceptance.Support;

/// <summary>
/// Timing-sensitive multi-node tests that run alone. Node time races real time, and other tests competing for the CPU
/// would make nodes fall behind it, which real nodes never do.
/// </summary>
[CollectionDefinition(nameof(Soak), DisableParallelization = true)]
public sealed class Soak;
