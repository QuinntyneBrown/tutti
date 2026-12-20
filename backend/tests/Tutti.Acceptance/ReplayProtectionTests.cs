// Traces to: L2-012, L2-016
using System.Text;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class ReplayProtectionTests
{
    private static readonly byte[] Key = MeshKey.Derive(Encoding.UTF8.GetBytes("replay tests factory secret 32b!"));
    private static readonly Guid Factory = Guid.NewGuid();
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    private static NodeDatabase NewDatabase(string? directory = null)
    {
        var database = new NodeDatabase(new AppDataPaths(directory ?? Directory.CreateTempSubdirectory("tutti-seq-").FullName));
        database.Initialize();
        return database;
    }

    private static long At(DateTimeOffset time) => HybridTimestamp.Pack(time.ToUnixTimeMilliseconds(), 0);

    // L2-012 AC1: identical bytes received again are rejected as a replay.
    [Fact]
    public async Task A_replayed_datagram_is_rejected_and_handled_once()
    {
        var time = new FakeTimeProvider(Start);
        var network = new SimulatedNetwork(time, seed: 3);
        var a = network.Join("a");
        var b = network.Join("b");
        var codec = new EnvelopeCodec(Key);
        var metrics = new MeshMetrics();
        var handled = new List<ReceivedMessage>();
        var done = new TaskCompletionSource();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var inbox = new MeshInbox(codec, metrics, new ReplayGuard(time), new LedgerClock(time)).RunAsync(b, m =>
        {
            handled.Add(m);
            if (m.Message is Ack { AckedSequence: 0 }) done.TrySetResult();
            return ValueTask.CompletedTask;
        }, stop.Token);

        var sender = new MeshSender(codec, new SequenceCounter(NewDatabase()), new LedgerClock(time), Factory, Guid.NewGuid());
        var datagram = sender.Seal(new Leave());
        await a.SendMulticastAsync(datagram);
        await a.SendMulticastAsync(datagram);
        await a.SendMulticastAsync(datagram);
        await a.SendMulticastAsync(sender.Seal(new Ack(0)));
        await done.Task.WaitAsync(stop.Token);

        Assert.Equal(2, handled.Count);
        Assert.Equal(2, metrics.RejectedCount(RejectionReasons.Replay));
        stop.Cancel();
        await Task.WhenAny(inbox);
    }

    // L2-012 AC1: the window accepts late arrivals once and rejects anything older than 1024.
    [Fact]
    public void The_window_accepts_out_of_order_numbers_once_and_rejects_old_ones()
    {
        var time = new FakeTimeProvider(Start);
        var guard = new ReplayGuard(time);
        var peer = Guid.NewGuid();
        var now = At(Start);

        Assert.Null(guard.Check(peer, 10, now));
        Assert.Null(guard.Check(peer, 5, now));
        Assert.Equal(RejectionReasons.Replay, guard.Check(peer, 5, now));
        Assert.Null(guard.Check(peer, 2000, now));
        Assert.Null(guard.Check(peer, 2000 - 1023, now));
        Assert.Equal(RejectionReasons.Replay, guard.Check(peer, 2000 - 1024, now));
        Assert.Equal(RejectionReasons.Replay, guard.Check(peer, 10, now));
        Assert.Equal(RejectionReasons.Replay, guard.Check(peer, 2000, now));
        Assert.Equal(RejectionReasons.Replay, guard.Check(peer, 0, now));
        Assert.Null(guard.Check(Guid.NewGuid(), 10, now)); // windows are per sender

        var random = new Random(9);
        var other = Guid.NewGuid();
        var seen = new HashSet<ulong>();
        ulong highest = 0;
        for (var i = 0; i < 20_000; i++)
        {
            var n = (ulong)random.Next(1, 30_000);
            var expectedNew = !seen.Contains(n) && (n > highest || highest - n < ReplayGuard.WindowSize);
            Assert.Equal(expectedNew ? null : RejectionReasons.Replay, guard.Check(other, n, now));
            if (expectedNew) { seen.Add(n); highest = Math.Max(highest, n); }
        }
    }

    // L2-012 AC2: the first datagram after a restart has a higher sequence number than any before it.
    [Fact]
    public void Sequence_numbers_keep_growing_across_restarts()
    {
        var directory = Directory.CreateTempSubdirectory("tutti-seq-").FullName;
        var time = new FakeTimeProvider(Start);
        var codec = new EnvelopeCodec(Key);
        var node = Guid.NewGuid();
        ulong highest = 0;

        for (var restart = 0; restart < 3; restart++)
        {
            var sender = new MeshSender(codec, new SequenceCounter(NewDatabase(directory)), new LedgerClock(time), Factory, node);
            var first = codec.Open(sender.Seal(new Leave())).Header!.Value.Sequence;
            Assert.True(first > highest, $"restart {restart}: {first} is not above {highest}");
            highest = first;
            for (var i = 0; i < (restart == 1 ? 1500 : 37); i++)
                highest = codec.Open(sender.Seal(new Ack(1))).Header!.Value.Sequence;
        }
    }

    // L2-012 AC3: a timestamp 121 s from the receiver's clock is rejected and the sender is flagged.
    [Fact]
    public void A_timestamp_121_seconds_off_is_rejected_as_clock_skew_and_flags_the_peer()
    {
        var time = new FakeTimeProvider(Start);
        var guard = new ReplayGuard(time);
        var ahead = Guid.NewGuid();
        var behind = Guid.NewGuid();

        Assert.Equal(RejectionReasons.ClockSkew, guard.Check(ahead, 1, At(Start.AddSeconds(121))));
        Assert.Equal(RejectionReasons.ClockSkew, guard.Check(behind, 1, At(Start.AddSeconds(-121))));
        Assert.Equal(new[] { ahead, behind }.Order(), guard.SkewedPeers.Order());

        // The skewed datagram did not use up its sequence number, and a good one clears the flag.
        Assert.Null(guard.Check(ahead, 1, At(Start.AddSeconds(119))));
        Assert.Equal(new[] { behind }, guard.SkewedPeers);
    }

    // L2-016 AC3: with clocks up to 60 s apart, every event a node writes after seeing another sorts after it.
    [Fact]
    public void Hlc_order_follows_causal_order_across_skewed_clocks()
    {
        var random = new Random(16);
        var skews = new[] { 0, 60, 23, 41 }.Select(s => TimeSpan.FromSeconds(s)).ToArray();
        var times = skews.Select(s => new FakeTimeProvider(Start + s)).ToArray();
        var clocks = times.Select(t => new LedgerClock(t)).ToArray();
        var guards = times.Select(t => new ReplayGuard(t)).ToArray();
        var ids = times.Select(_ => Guid.NewGuid()).ToArray();
        var sequences = new ulong[times.Length];

        var previous = clocks[0].Now();
        var from = 0;
        for (var step = 0; step < 2000; step++)
        {
            var advance = TimeSpan.FromMilliseconds(random.Next(0, 50));
            foreach (var t in times) t.Advance(advance);

            var to = random.Next(times.Length);
            if (to != from)
            {
                // A message carrying the last event's timestamp goes from one node to the next.
                Assert.Null(guards[to].Check(ids[from], ++sequences[from], previous));
                clocks[to].Receive(previous);
            }
            var next = clocks[to].Now();
            Assert.True(next > previous, $"step {step}: node {to} wrote {next} after seeing {previous}");
            previous = next;
            from = to;
        }
    }

    // L2-016 AC3: accepting a datagram merges its timestamp into the receiver's clock.
    [Fact]
    public async Task The_inbox_merges_accepted_timestamps_into_the_clock()
    {
        var ahead = new FakeTimeProvider(Start.AddSeconds(60));
        var behind = new FakeTimeProvider(Start);
        var network = new SimulatedNetwork(behind, seed: 5);
        var a = network.Join("a");
        var b = network.Join("b");
        var codec = new EnvelopeCodec(Key);
        var clockB = new LedgerClock(behind);
        var got = new TaskCompletionSource<ReceivedMessage>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var inbox = new MeshInbox(codec, new MeshMetrics(), new ReplayGuard(behind), clockB)
            .RunAsync(b, m => { got.TrySetResult(m); return ValueTask.CompletedTask; }, stop.Token);

        var sender = new MeshSender(codec, new SequenceCounter(NewDatabase()), new LedgerClock(ahead), Factory, Guid.NewGuid());
        await a.SendMulticastAsync(sender.Seal(new Leave()));
        var received = await got.Task.WaitAsync(stop.Token);

        Assert.True(clockB.Now() > received.Header.Timestamp);
        stop.Cancel();
        await Task.WhenAny(inbox);
    }
}
