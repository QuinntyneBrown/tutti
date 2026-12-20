using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using System.Security.Cryptography;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;

namespace Tutti.Node.Mesh;

/// <summary>The header fields of a datagram other than the magic, the type and the nonce (L2-011).</summary>
public readonly record struct EnvelopeHeader(Guid FactoryId, Guid Sender, ulong Sequence, long Timestamp, byte Version = EnvelopeLayout.ProtocolVersion);

/// <summary>Either an authenticated message or the reason the datagram was rejected.</summary>
public sealed record OpenResult(EnvelopeHeader? Header, MeshMessage? Message, string? Rejection)
{
    public bool Accepted => Rejection is null;
}

public sealed class MessageTooLargeException(int size, int max)
    : InvalidOperationException($"The datagram would be {size} bytes; the maximum is {max}. Send it as a chunked transfer.");

public static class RejectionReasons
{
    public const string BadMagic = "bad-magic";
    public const string Truncated = "truncated";
    public const string TooLarge = "too-large";
    public const string AuthFailed = "auth-failed";
    public const string Malformed = "malformed";
    public const string UnknownType = "unknown-type";
    public const string IncompatibleVersion = "incompatible-version";
    public const string Replay = "replay";
    public const string ClockSkew = "clock-skew";
    public const string RateLimit = "rate-limit";
}

/// <summary>Byte offsets of the header (L2-011).</summary>
public static class EnvelopeLayout
{
    public const byte ProtocolVersion = 1;
    public const int DefaultMaxDatagram = 1200;
    public const int HeaderSize = 66;
    public const int TagSize = 16;
    public const int Overhead = HeaderSize + TagSize;
}

/// <summary>The mesh key: HKDF-SHA256(secret, info "tutti-mesh-v1"), 32 bytes.</summary>
public static class MeshKey
{
    public const int Size = 32;

    public static byte[] Derive(ReadOnlySpan<byte> secret)
    {
        var key = new byte[Size];
        HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, key, salt: [], info: "tutti-mesh-v1"u8);
        return key;
    }
}

/// <summary>Seals messages into datagrams and opens datagrams back into messages (L2-011).</summary>
public sealed class EnvelopeCodec
{
    private static readonly byte[] Magic = "TUTI"u8.ToArray();
    private readonly byte[] _key;
    private long _decryptAttempts;

    public EnvelopeCodec(byte[] key, int maxDatagram = EnvelopeLayout.DefaultMaxDatagram)
    {
        if (key.Length != MeshKey.Size) throw new ArgumentException($"The mesh key must be {MeshKey.Size} bytes.", nameof(key));
        if (maxDatagram < EnvelopeLayout.Overhead) throw new ArgumentOutOfRangeException(nameof(maxDatagram));
        _key = key.ToArray();
        MaxDatagram = maxDatagram;
    }

    public int MaxDatagram { get; }

    /// <summary>The most body bytes one datagram can hold.</summary>
    public int MaxBody => MaxDatagram - EnvelopeLayout.Overhead;

    /// <summary>How many datagrams reached the decryption step.</summary>
    public long DecryptAttempts => Interlocked.Read(ref _decryptAttempts);

    public byte[] Seal(EnvelopeHeader header, MeshMessage message) => SealBody(header, message.Type, MessageBodies.Write(message));

    public byte[] SealBody(EnvelopeHeader header, MeshMessageType type, ReadOnlySpan<byte> body)
    {
        var size = EnvelopeLayout.Overhead + body.Length;
        if (size > MaxDatagram) throw new MessageTooLargeException(size, MaxDatagram);

        var datagram = new byte[size];
        var head = datagram.AsSpan(0, EnvelopeLayout.HeaderSize);
        Magic.CopyTo(head);
        head[4] = header.Version;
        head[5] = (byte)type;
        header.FactoryId.TryWriteBytes(head[6..22], bigEndian: true, out _);
        header.Sender.TryWriteBytes(head[22..38], bigEndian: true, out _);
        BinaryPrimitives.WriteUInt64BigEndian(head[38..46], header.Sequence);
        BinaryPrimitives.WriteInt64BigEndian(head[46..54], header.Timestamp);
        var nonce = head[54..66];
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, EnvelopeLayout.TagSize);
        aes.Encrypt(nonce, body, datagram.AsSpan(EnvelopeLayout.HeaderSize, body.Length), datagram.AsSpan(size - EnvelopeLayout.TagSize), head);
        return datagram;
    }

    public OpenResult Open(ReadOnlySpan<byte> datagram)
    {
        // Cheapest checks first: a datagram that is not ours costs no decryption (L2-011 AC3).
        if (datagram.Length < Magic.Length || !datagram[..Magic.Length].SequenceEqual(Magic)) return Reject(RejectionReasons.BadMagic);
        if (datagram.Length < EnvelopeLayout.Overhead) return Reject(RejectionReasons.Truncated);
        if (datagram.Length > MaxDatagram) return Reject(RejectionReasons.TooLarge);

        var head = datagram[..EnvelopeLayout.HeaderSize];
        // L2-013: another major version is not decrypted; its stable prefix is reported, unauthenticated.
        if (head[4] != EnvelopeLayout.ProtocolVersion)
            return new OpenResult(ReadHeader(head), null, RejectionReasons.IncompatibleVersion);
        var ciphertext = datagram[EnvelopeLayout.HeaderSize..^EnvelopeLayout.TagSize];
        var tag = datagram[^EnvelopeLayout.TagSize..];
        var body = new byte[ciphertext.Length];

        Interlocked.Increment(ref _decryptAttempts);
        try
        {
            using var aes = new AesGcm(_key, EnvelopeLayout.TagSize);
            aes.Decrypt(head[54..66], ciphertext, tag, body, head);
        }
        catch (AuthenticationTagMismatchException)
        {
            return Reject(RejectionReasons.AuthFailed);
        }

        var header = ReadHeader(head);
        try
        {
            var message = MessageBodies.Read((MeshMessageType)head[5], body);
            return message is null ? new OpenResult(header, null, RejectionReasons.UnknownType) : new OpenResult(header, message, null);
        }
        catch (MalformedBodyException)
        {
            return new OpenResult(header, null, RejectionReasons.Malformed);
        }
    }

    private static OpenResult Reject(string reason) => new(null, null, reason);

    private static EnvelopeHeader ReadHeader(ReadOnlySpan<byte> head) => new(
        new Guid(head[6..22], bigEndian: true),
        new Guid(head[22..38], bigEndian: true),
        BinaryPrimitives.ReadUInt64BigEndian(head[38..46]),
        BinaryPrimitives.ReadInt64BigEndian(head[46..54]),
        head[4]);
}

/// <summary>An authenticated message and where it came from.</summary>
public sealed record ReceivedMessage(IPEndPoint From, EnvelopeHeader Header, MeshMessage Message);

/// <summary>The only path from the transport to the application: rejected datagrams are counted and dropped.</summary>
public sealed class MeshInbox(
    EnvelopeCodec codec,
    MeshMetrics metrics,
    ReplayGuard? replay = null,
    LedgerClock? clock = null,
    PeerRateLimiter? limiter = null,
    ILogger? logger = null)
{
    public async Task RunAsync(
        IMeshTransport transport,
        Func<ReceivedMessage, ValueTask> handler,
        CancellationToken cancellationToken,
        Func<IPEndPoint, EnvelopeHeader, ValueTask>? onIncompatible = null)
    {
        try
        {
            await foreach (var datagram in transport.ReceiveAllAsync(cancellationToken))
            {
                metrics.Received(); // every datagram, valid or not (L2-054)
                // L2-046 AC2: limit each source before spending any work on its datagram.
                if (limiter is not null && !limiter.TryTake(datagram.From))
                {
                    metrics.Rejected(RejectionReasons.RateLimit);
                    continue;
                }
                try
                {
                    await HandleOneAsync(datagram, handler, onIncompatible);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    // L2-046: nothing a peer sends stops the loop. Log the type, never the payload.
                    logger?.LogWarning("A mesh message from {From} could not be handled: {Error}", datagram.From, ex.GetType().Name + ": " + ex.Message);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task HandleOneAsync(ReceivedDatagram datagram, Func<ReceivedMessage, ValueTask> handler, Func<IPEndPoint, EnvelopeHeader, ValueTask>? onIncompatible)
    {
        OpenResult opened;
        try { opened = codec.Open(datagram.Payload.Span); }
        catch (Exception) { metrics.Rejected(RejectionReasons.Malformed); return; }

        if (opened.Accepted)
        {
            var header = opened.Header!.Value;
            // L2-012: only authenticated datagrams reach the replay window, so forgeries cannot move it.
            var replayed = replay?.Check(header.Sender, header.Sequence, header.Timestamp);
            if (replayed is not null) { metrics.Rejected(replayed); return; }
            clock?.Receive(header.Timestamp);
            await handler(new ReceivedMessage(datagram.From, header, opened.Message!));
        }
        // L2-013: an unknown type within the same version is ignored, not counted as an attack.
        else if (opened.Rejection != RejectionReasons.UnknownType)
        {
            metrics.Rejected(opened.Rejection!);
            if (opened.Rejection == RejectionReasons.IncompatibleVersion && onIncompatible is not null)
                await onIncompatible(datagram.From, opened.Header!.Value);
        }
    }
}

/// <summary>
/// The mesh's counters (L2-011, L2-054) on the <c>Tutti.Mesh</c> meter: <c>mesh_datagrams_sent_total</c>,
/// <c>mesh_datagrams_received_total</c> and <c>mesh_rejected_total{reason}</c>. Totals are also kept here for
/// <c>/api/metrics</c>.
/// </summary>
public sealed class MeshMetrics : IDisposable
{
    public const string MeterName = "Tutti.Mesh";
    private readonly Meter _meter = new(MeterName);
    private readonly Counter<long> _rejected;
    private readonly Counter<long> _sent;
    private readonly Counter<long> _received;
    private readonly ConcurrentDictionary<string, long> _totals = new();
    private long _sentTotal;
    private long _receivedTotal;

    public MeshMetrics()
    {
        _rejected = _meter.CreateCounter<long>("mesh_rejected_total", description: "Mesh datagrams rejected before the application saw them.");
        _sent = _meter.CreateCounter<long>("mesh_datagrams_sent_total", description: "Mesh datagrams this node sent.");
        _received = _meter.CreateCounter<long>("mesh_datagrams_received_total", description: "Mesh datagrams this node received, valid or not.");
    }

    public void Rejected(string reason)
    {
        _totals.AddOrUpdate(reason, 1, (_, n) => n + 1);
        _rejected.Add(1, new KeyValuePair<string, object?>("reason", reason));
    }

    public void Sent()
    {
        Interlocked.Increment(ref _sentTotal);
        _sent.Add(1);
    }

    public void Received()
    {
        Interlocked.Increment(ref _receivedTotal);
        _received.Add(1);
    }

    public long SentCount => Interlocked.Read(ref _sentTotal);

    public long ReceivedCount => Interlocked.Read(ref _receivedTotal);

    public long RejectedCount(string reason) => _totals.GetValueOrDefault(reason);

    public IReadOnlyDictionary<string, long> RejectedTotals() => new Dictionary<string, long>(_totals);

    public void Dispose() => _meter.Dispose();
}
