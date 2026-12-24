namespace Tutti.Integration;

/// <summary>
/// A test that uses real processes (git, the shell's tools). It runs only when TUTTI_INTEGRATION=1, so
/// <c>npm test</c> starts no child process (L2-057 AC1, ADR-0002).
/// </summary>
public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TUTTI_INTEGRATION") != "1") Skip = "Set TUTTI_INTEGRATION=1 to run integration tests.";
    }
}

/// <inheritdoc cref="IntegrationFactAttribute"/>
public sealed class IntegrationTheoryAttribute : TheoryAttribute
{
    public IntegrationTheoryAttribute() => Skip = new IntegrationFactAttribute().Skip;
}
