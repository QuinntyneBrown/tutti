// Traces to: L2-011
using System.Net;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Mesh;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class MessageEnvelopeTests
{
    private static readonly byte[] Secret = Encoding.UTF8.GetBytes("factory secret for tests, 32 b!!");
    private static readonly Guid Factory = Guid.Parse("6b0c3a52-6a0e-4c1e-9d55-1f7f1b3e2a10");
    private static readonly Guid Sender = Guid.Parse("0e5d7a8b-0c4b-4f61-8a3c-7c2a7e5b9d01");

    private static EnvelopeCodec Codec(byte[]? secret = null, int max = EnvelopeLayout.DefaultMaxDatagram) =>
        new(MeshKey.Derive(secret ?? Secret), max);

    private static EnvelopeHeader Header(ulong sequence = 7) => new(Factory, Sender, sequence, 0x0193_0000_0000_0001);

    private static Announce SampleAnnounce(string name = "Quinn's Studio Mac", params Guid[] jobs) => new(
        name, 1, new IPEndPoint(IPAddress.Parse("192.168.1.20"), 47701), ["kind:implement", "label:gpu"],
        4, 3, true, jobs, [new DigestEntry(Sender, 42)]);

    // L2-011 AC1: every message fits in 1200 bytes and decodes to an equal message.
    [Fact]
    public void Random_messages_round_trip_within_the_size_limit()
    {
        var codec = Codec();
        var random = new Random(1234);
        for (var i = 0; i < 500; i++)
        {
            var message = RandomMessage(random);
            var header = new EnvelopeHeader(Guid.NewGuid(), Guid.NewGuid(), (ulong)random.NextInt64(), random.NextInt64());

            byte[] datagram;
            try { datagram = codec.Seal(header, message); }
            catch (MessageTooLargeException) { continue; }

            Assert.InRange(datagram.Length, EnvelopeLayout.Overhead, 1200);
            var opened = codec.Open(datagram);
            Assert.True(opened.Accepted, opened.Rejection);
            Assert.Equal(header, opened.Header);
            Assert.Equal(message, opened.Message);
        }
    }

    // L2-011 AC1: a message that would not fit is refused, never sent oversized.
    [Fact]
    public void A_message_over_the_maximum_is_refused_when_it_is_encoded()
    {
        var huge = SampleAnnounce() with { Capabilities = Enumerable.Range(0, 200).Select(i => $"label:capability-{i}").ToList() };
        Assert.Throws<MessageTooLargeException>(() => Codec().Seal(Header(), huge));

        var small = Codec(max: 300);
        var fits = small.Seal(Header(), new Ack(9));
        Assert.True(fits.Length <= 300);
        Assert.Throws<MessageTooLargeException>(() => small.Seal(Header(), SampleAnnounce() with
        {
            RunningJobs = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToList(),
        }));
    }

    // L2-011 AC2: any single changed bit after the magic fails authentication.
    [Fact]
    public void Every_single_bit_flip_after_the_magic_is_rejected_as_auth_failed()
    {
        var codec = Codec();
        var datagram = codec.Seal(Header(), SampleAnnounce(jobs: Guid.NewGuid()));

        for (var bit = 4 * 8; bit < datagram.Length * 8; bit++)
        {
            if (bit / 8 == 4) continue; // the version byte: L2-013, checked before decryption
            var tampered = datagram.ToArray();
            tampered[bit / 8] ^= (byte)(1 << (bit % 8));
            var opened = codec.Open(tampered);
            Assert.False(opened.Accepted, $"bit {bit} was accepted");
            Assert.Equal(RejectionReasons.AuthFailed, opened.Rejection);
            Assert.Null(opened.Message);
        }
    }

    // L2-011: a datagram sealed with another factory's secret does not authenticate.
    [Fact]
    public void A_datagram_from_another_factory_is_rejected_as_auth_failed()
    {
        var foreign = Codec(Encoding.UTF8.GetBytes("someone else's factory secret!!!")).Seal(Header(), new Leave());
        Assert.Equal(RejectionReasons.AuthFailed, Codec().Open(foreign).Rejection);
    }

    // L2-011 AC3: a datagram whose magic is not TUTI is dropped without decrypting it.
    [Fact]
    public void A_datagram_without_the_magic_is_dropped_before_decryption()
    {
        var codec = Codec();
        var datagram = codec.Seal(Header(), new Leave());
        for (var bit = 0; bit < 32; bit++)
        {
            var tampered = datagram.ToArray();
            tampered[bit / 8] ^= (byte)(1 << (bit % 8));
            Assert.Equal(RejectionReasons.BadMagic, codec.Open(tampered).Rejection);
        }
        Assert.Equal(RejectionReasons.BadMagic, codec.Open("HTTP/1.1 200 OK\r\n\r\n"u8).Rejection);
        Assert.Equal(0, codec.DecryptAttempts);
    }

    // L2-011: short, oversized and badly formed datagrams are rejected with their own reasons.
    [Fact]
    public void Short_oversized_and_malformed_datagrams_are_rejected()
    {
        var codec = Codec();
        var datagram = codec.Seal(Header(), new Ack(1));
        Assert.Equal(RejectionReasons.Truncated, codec.Open(datagram.AsSpan(0, EnvelopeLayout.Overhead - 1)).Rejection);

        var oversized = new byte[1201];
        datagram.AsSpan(0, EnvelopeLayout.HeaderSize).CopyTo(oversized);
        Assert.Equal(RejectionReasons.TooLarge, codec.Open(oversized).Rejection);

        var cut = codec.SealBody(Header(), MeshMessageType.Announce, [5, (byte)'Q']);
        Assert.Equal(RejectionReasons.Malformed, codec.Open(cut).Rejection);
    }

    // L2-011 AC4: an Announce that names a job shows no plaintext node name, capability or job ID.
    [Fact]
    public void An_announce_leaks_no_plaintext()
    {
        var job = Guid.NewGuid();
        var datagram = Codec().Seal(Header(), SampleAnnounce("Quinn's Studio Mac", job));

        AssertAbsent(datagram, Encoding.UTF8.GetBytes("Quinn's Studio Mac"));
        AssertAbsent(datagram, Encoding.UTF8.GetBytes("Studio"));
        AssertAbsent(datagram, Encoding.UTF8.GetBytes("label:gpu"));
        AssertAbsent(datagram, job.ToByteArray());
        AssertAbsent(datagram, job.ToByteArray(bigEndian: true));
    }

    // L2-011 AC2, AC3: through the inbox, only authentic messages reach the application, and rejections are counted.
    [Fact]
    public async Task The_inbox_hands_on_only_authentic_messages_and_counts_rejections()
    {
        var network = new SimulatedNetwork(new FakeTimeProvider(), seed: 1);
        var a = network.Join("a");
        var b = network.Join("b");
        var codec = Codec();
        var metrics = new MeshMetrics();
        var received = new List<ReceivedMessage>();
        var last = new TaskCompletionSource();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var inbox = new MeshInbox(codec, metrics).RunAsync(b, m =>
        {
            received.Add(m);
            if (m.Message is Ack { AckedSequence: 99 }) last.TrySetResult();
            return ValueTask.CompletedTask;
        }, stop.Token);

        var valid = codec.Seal(Header(1), SampleAnnounce());
        var flipped = valid.ToArray();
        flipped[40] ^= 0x01;
        var noMagic = valid.ToArray();
        noMagic[0] = (byte)'X';
        var foreign = Codec(Encoding.UTF8.GetBytes("someone else's factory secret!!!")).Seal(Header(2), new Leave());

        await a.SendMulticastAsync(flipped);
        await a.SendMulticastAsync(noMagic);
        await a.SendMulticastAsync(foreign);
        await a.SendMulticastAsync(valid);
        await a.SendMulticastAsync(codec.Seal(Header(3), new Ack(99)));
        await last.Task.WaitAsync(stop.Token);

        Assert.Equal(2, received.Count);
        Assert.Equal(SampleAnnounce(), received[0].Message);
        Assert.Equal(a.LocalEndpoint, received[0].From);
        Assert.Equal(2, metrics.RejectedCount(RejectionReasons.AuthFailed));
        Assert.Equal(1, metrics.RejectedCount(RejectionReasons.BadMagic));

        stop.Cancel();
        await Task.WhenAny(inbox);
    }

    // L2-013, L2-039 AC6 (issue 086): Announce carries optional CPU and RTT echoes in a trailing extension.
    [Fact]
    public void Announce_round_trips_cpu_and_rtt_echoes_while_staying_compatible_with_legacy_announces()
    {
        var codec = Codec();
        var rich = SampleAnnounce() with
        {
            Kinds = ["implement", "test"],
            HeardPrefixes = [0x11223344u],
            CpuPercent = 73,
            SentAtMs = 123456u,
            RttEchoes = [new RttEcho(0x11223344u, 121000u, 1990u)],
        };
        var opened = codec.Open(codec.Seal(Header(10), rich));
        Assert.True(opened.Accepted, opened.Rejection);
        Assert.Equal(rich, opened.Message);

        var legacy = SampleAnnounce() with { Kinds = ["implement"] };
        var openedLegacy = codec.Open(codec.Seal(Header(11), legacy));
        Assert.True(openedLegacy.Accepted, openedLegacy.Rejection);
        var decodedLegacy = Assert.IsType<Announce>(openedLegacy.Message);
        Assert.Null(decodedLegacy.CpuPercent);
        Assert.Null(decodedLegacy.SentAtMs);
        Assert.Null(decodedLegacy.RttEchoes);
    }

    private static void AssertAbsent(byte[] haystack, byte[] needle) =>
        Assert.True(haystack.AsSpan().IndexOf(needle) < 0, $"found plaintext '{Convert.ToHexString(needle)}' in the datagram");

    private static MeshMessage RandomMessage(Random random) => random.Next(3) switch
    {
        0 => new Leave(),
        1 => new Ack((ulong)random.NextInt64()),
        _ => new Announce(
            RandomText(random, random.Next(0, 60)),
            (byte)random.Next(1, 4),
            random.Next(2) == 0
                ? new IPEndPoint(new IPAddress(random.NextInt64(0, uint.MaxValue)), random.Next(1, 65536))
                : new IPEndPoint(new IPAddress(Enumerable.Range(0, 16).Select(_ => (byte)random.Next(256)).ToArray()), random.Next(1, 65536)),
            Enumerable.Range(0, random.Next(0, 12)).Select(_ => RandomText(random, random.Next(1, 30))).ToList(),
            random.Next(0, 65), random.Next(0, 65), random.Next(2) == 0,
            Enumerable.Range(0, random.Next(0, 10)).Select(_ => Guid.NewGuid()).ToList(),
            Enumerable.Range(0, random.Next(0, 30)).Select(_ => new DigestEntry(Guid.NewGuid(), random.NextInt64(0, long.MaxValue))).ToList()),
    };

    private static string RandomText(Random random, int length) =>
        new(Enumerable.Range(0, length).Select(_ => "abcdefghijklmnopqrstuvwxyz é—✓:-0123456789"[random.Next(42)]).ToArray());
}
