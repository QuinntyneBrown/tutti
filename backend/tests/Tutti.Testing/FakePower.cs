using Tutti.Node.Seams;

namespace Tutti.Testing;

/// <summary>A sleep hold and a battery the test sets (L2-280).</summary>
public sealed class FakePower : ISleepBlocker, IPowerSource
{
    public bool Held { get; private set; }
    public bool Available { get; set; } = true;
    public PowerReading Reading { get; set; }

    public bool Hold() => Held = Available;
    public void Release() => Held = false;
    public PowerReading Read() => Reading;
}
