namespace Tutti.Node.Telemetry;

public sealed class Rows(object[] items)
{
    public int Count => items.Length;
    public object? At(long cycle) => Count == 0 ? null : items[(cycle - 1) % Count];
}

public abstract class SampleSource(TelemetryOptions options, TimeProvider clock, int intervalMs,
    ILogger logger) : BackgroundService, IStateSource
{
    protected TimeProvider Clock => clock;
    protected TelemetryOptions Options => options;
    volatile IReadOnlyDictionary<int, Sample> snapshot = new Dictionary<int, Sample>();
    public IReadOnlyDictionary<int, Sample> Snapshot => snapshot;
    public abstract IReadOnlyDictionary<int, Sample> Capture();
    public event Action<SampleSource>? SamplingFailed;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Destination == null) return;
        bool failing = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                snapshot = Capture();
                failing = false;
            }
            catch (Exception ex)
            {
                // Preserve the last sample and its timestamp. Avoid logging paths or other inputs.
                if (!failing)
                {
                    logger.LogWarning("Sampling failed ({Error})", ex.GetType().Name);
                    SamplingFailed?.Invoke(this);
                }
                failing = true;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(intervalMs), clock, stoppingToken);
        }
    }
}
