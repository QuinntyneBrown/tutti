// Traces to: L2-057 AC8
using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;

namespace Tutti.Acceptance.Support;

internal static class SettledClock
{
    // As in 084, give real work (including SQLite commits) time to complete
    // before charging a timer tick to a short protocol deadline.
    public static async Task DriveSettled(this FakeTimeProvider clock, Func<bool> condition, int maxMs = 30_000)
    {
        const int stepMs = 20;
        var elapsed = Stopwatch.StartNew();
        var moved = 0;
        while (!condition())
        {
            if (elapsed.ElapsedMilliseconds < 100)
            {
                await Task.Delay(5);
                continue;
            }
            if (moved + stepMs > maxMs)
                throw new TimeoutException($"Condition still pending after {moved} ms of node time.");
            clock.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            elapsed.Restart();
        }
    }

    public static async Task<T> DriveSettled<T>(this FakeTimeProvider clock, Task<T> task, int maxMs = 30_000)
    {
        await clock.DriveSettled(() => task.IsCompleted, maxMs);
        return await task;
    }
}
