namespace Tutti.Acceptance.Support;

/// <summary>
/// The tests of the client API examples (L2-085 to L2-088), which start curl, Node.js, Python or Chromium for each step.
/// They run alone, after the rest: those programs load every core, and the timing-sensitive tests beside them would
/// fall behind.
/// </summary>
[CollectionDefinition(nameof(Examples), DisableParallelization = true)]
public sealed class Examples;
