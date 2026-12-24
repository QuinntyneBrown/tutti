// Traces to: L2-283 AC1, AC4 (heartbeats of a day-long job)
using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
using Xunit.Abstractions;

namespace Tutti.Benchmarks;

public sealed class HeartbeatBenchmarks(ITestOutputHelper output)
{
    private const int Day = 17_280; // one every 5 s for 24 hours

    /// <summary>
    /// The heartbeats are written straight into the database, as an older version left them, because recording them one by
    /// one is what this measures. "Next" is the time to store one more; the start-up is a new process opening the ledger.
    /// </summary>
    [Fact]
    public async Task A_day_of_heartbeats()
    {
        if (!Bench.Enabled) return;
        var few = await MeasureAsync(100);
        var day = await MeasureAsync(Day);
        Bench.Report(output, "heartbeats", new { at100 = few, at17280 = day, ratio = Math.Round(day.NextP50Ms / few.NextP50Ms, 2) });
        Assert.True(day.NextP50Ms <= 2 * few.NextP50Ms, $"{day.NextP50Ms} ms at {Day} heartbeats, {few.NextP50Ms} ms at 100");
    }

    private sealed record Result(double NextP50Ms, double NextP95Ms, double FirstMs, double StartMs, int Events);

    private static async Task<Result> MeasureAsync(int heartbeats)
    {
        await using var node = new TestNode();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var me = ledger.NodeId;
        var job = ledger.Record(new JobCreated { JobId = Guid.NewGuid(), Draft = new JobDraft { Kind = JobKind.Implement, Title = "Long", Prompt = "Long" } }).JobId;
        ledger.Record(new JobClaimed { JobId = job, Node = me });
        var last = ledger.Record(new JobStarted { JobId = job, Node = me });
        using (var connection = node.Services.GetRequiredService<NodeDatabase>().Open())
        using (var tx = connection.BeginTransaction())
        {
            for (var i = 1; i <= heartbeats; i++)
            {
                LedgerEvent beat = new JobHeartbeat { JobId = job, Node = me, Origin = me, Sequence = last.Sequence + i, Timestamp = last.Timestamp + i };
                using var insert = LedgerSql.Insert(connection, tx, beat);
                insert.ExecuteNonQuery();
            }
            tx.Commit();
        }
        var starting = Stopwatch.StartNew();
        store.MaxTimestamp();
        store.Digest();
        starting.Stop();
        var timings = new List<double>();
        for (var i = 0; i < 101; i++)
        {
            var watch = Stopwatch.StartNew();
            ledger.Record(new JobHeartbeat { JobId = job, Node = me });
            timings.Add(watch.Elapsed.TotalMilliseconds);
        }
        var rest = timings.Skip(1).ToList();
        return new Result(Math.Round(Bench.Percentile(rest, 50), 2), Math.Round(Bench.Percentile(rest, 95), 2), Math.Round(timings[0], 1),
            Math.Round(starting.Elapsed.TotalMilliseconds, 1), store.CountEvents());
    }

    private static class LedgerSql
    {
        public static SqliteCommand Insert(SqliteConnection connection, SqliteTransaction tx, LedgerEvent e)
        {
            var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO ledger_events (origin, seq, job_id, hlc, type, body) VALUES ($o, $s, $j, $h, $t, $b);";
            cmd.Parameters.AddWithValue("$o", e.Origin.ToString());
            cmd.Parameters.AddWithValue("$s", e.Sequence);
            cmd.Parameters.AddWithValue("$j", e.JobId.ToString());
            cmd.Parameters.AddWithValue("$h", e.Timestamp);
            cmd.Parameters.AddWithValue("$t", e.Type);
            cmd.Parameters.AddWithValue("$b", System.Text.Json.JsonSerializer.Serialize(e, LedgerJson.Options));
            return cmd;
        }
    }
}
