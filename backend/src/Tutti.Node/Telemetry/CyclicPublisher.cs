namespace Tutti.Node.Telemetry;

public sealed record Sample(long SampledMs, int ValidMs, object Data);

public interface IStateSource
{
    IReadOnlyDictionary<int, Sample> Snapshot { get; }
}

public sealed class CyclicPublisher(TelemetryOptions options, TelemetryLink link, TimeProvider clock,
    IEnumerable<IStateSource> sources) : BackgroundService
{
    const int Period = 50;
    long cycle, missed;

    public static (long Next, long Missed) Advance(long deadline, long now)
    {
        long skipped = Math.Max(0, (now - deadline) / Period);
        return (deadline + (skipped + 1) * Period, skipped);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Destination == null) return;
        await link.Bound.WaitAsync(stoppingToken);
        long start = clock.GetTimestamp();
        long Elapsed() => (long)clock.GetElapsedTime(start).TotalMilliseconds;
        long deadline = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            long delay = deadline - Elapsed();
            if (delay > 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(delay), clock, stoppingToken);
                continue;
            }
            Publish();
            var (next, skipped) = Advance(deadline, Elapsed());
            missed += skipped;
            deadline = next;
        }
    }

    void Publish()
    {
        cycle++;
        var samples = sources.SelectMany(source => source.Snapshot).ToDictionary();
        var capturedMs = clock.GetUtcNow().ToUnixTimeMilliseconds();
        samples[12] = new(capturedMs, Period, new
        {
            missed, link.Dropped, link.Errors, link.Sent, periodMs = Period, groups = 20, options.PathMtu
        });
        for (int id = 1; id <= 20; id++)
        {
            samples.TryGetValue(id, out var sample);
            long? ageMs = capturedMs - sample?.SampledMs;
            link.Send(id, capturedMs, new
            {
                cycle, capturedMs, sampledMs = sample?.SampledMs, ageMs,
                stale = sample == null || ageMs < 0 || ageMs > sample.ValidMs, data = sample?.Data is Rows rows
                    ? new { rows.Count, item = rows.At(cycle) } : sample?.Data
            });
        }
    }
}
