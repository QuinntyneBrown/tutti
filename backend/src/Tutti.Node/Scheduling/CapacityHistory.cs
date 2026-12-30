using Tutti.Node.Api;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Scheduling;

public sealed record SlotUsage(Guid Node, string Name, double Hours, double Busy, double Unavailable, double Observed)
{
    public double? Percent => Hours > 0 ? 100 * Busy / Hours : null;
}

public sealed record Coverage(SlotUsage[] Computers, bool Partial)
{
    public double Hours => Computers.Sum(c => c.Hours);
    public double Busy => Computers.Sum(c => c.Busy);
    public double Unavailable => Computers.Sum(c => c.Unavailable);
    public double? Percent => Hours > 0 ? 100 * Busy / Hours : null;
}

// Count acquired slots, including preparation. Treat gaps between samples as unknown.
public sealed class CapacityHistory(NodeDatabase database, CurrentFactory factory, FactoryDiagnostics diagnostics,
    TimeProvider time, ILogger<CapacityHistory> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10), time);
        var previous = new Dictionary<Guid, (long First, long Last, int Slots, int Busy, int Down, string Name)>();
        Guid? active = null;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (factory.Membership?.FactoryId != active)
            {
                previous.Clear();
                active = factory.Membership?.FactoryId;
            }
            if (active is not Guid id) continue;
            try
            {
                var now = time.GetUtcNow().ToUnixTimeMilliseconds();
                using var db = database.Open();
                using var tx = db.BeginTransaction();
                foreach (var c in diagnostics.Computers())
                {
                    var slots = c.Reason() is "ready" or "busy" ? c.Slots : 0;
                    var busy = Math.Clamp(slots - c.Free, 0, slots);
                    var down = c.Slots - slots;
                    var first = now;
                    if (previous.TryGetValue(c.Id, out var last) && now - last.Last is > 0 and <= 20000)
                    {
                        using var extend = LedgerStore.Command(db, tx, """
                            UPDATE slot_history SET last_ms=$now WHERE factory=$f AND node=$n AND first_ms=$first
                            """, ("$now", now), ("$f", id.ToString()), ("$n", c.Id.ToString()), ("$first", last.First));
                        if (extend.ExecuteNonQuery() == 1 && (slots, busy, down, c.Name) == (last.Slots, last.Busy, last.Down, last.Name))
                        {
                            previous[c.Id] = last with { Last = now };
                            continue;
                        }
                    }
                    using var insert = LedgerStore.Command(db, tx, """
                        INSERT OR IGNORE INTO slot_history VALUES ($f,$n,$name,$t,$t,$s,$b,$d)
                        """, ("$f", id.ToString()), ("$n", c.Id.ToString()), ("$name", c.Name),
                        ("$t", first), ("$s", slots), ("$b", busy), ("$d", down));
                    insert.ExecuteNonQuery();
                    previous[c.Id] = (first, now, slots, busy, down, c.Name);
                }
                using var prune = LedgerStore.Command(db, tx, "DELETE FROM slot_history WHERE last_ms < $cutoff",
                    ("$cutoff", now - 365L * 86400000));
                prune.ExecuteNonQuery();
                tx.Commit();
            }
            catch (Microsoft.Data.Sqlite.SqliteException ex)
            {
                previous.Clear();
                log.LogWarning(ex, "Could not record slot history");
            }
        }
    }

    public Coverage Read(DateTimeOffset from, DateTimeOffset to)
    {
        if (factory.Membership is not { } member || from >= to) return new([], true);
        using var db = database.Open();
        using var cmd = LedgerStore.Command(db, null, """
            WITH periods AS (
                SELECT *, (min(last_ms,$end)-max(first_ms,$start))/3600000.0 AS h FROM slot_history
                WHERE factory=$f AND last_ms>$start AND first_ms<$end
            )
            SELECT node, name, sum(h*slots), sum(h*busy), sum(h*unavailable), sum(h), max(last_ms)
            FROM periods GROUP BY node ORDER BY name,node
            """, ("$start", from.ToUnixTimeMilliseconds()), ("$end", to.ToUnixTimeMilliseconds()), ("$f", member.FactoryId.ToString()));
        using var rows = cmd.ExecuteReader();
        var usage = new List<SlotUsage>();
        while (rows.Read())
            usage.Add(new(Guid.Parse(rows.GetString(0)), rows.GetString(1), rows.GetDouble(2), rows.GetDouble(3),
                rows.GetDouble(4), rows.GetDouble(5)));
        return new([.. usage], usage.Count == 0 || usage.Any(x => x.Observed + 1e-9 < (to - from).TotalHours));
    }
}
