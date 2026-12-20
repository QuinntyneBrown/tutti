using System.Security.Cryptography;
using System.Text;

namespace Tutti.Node.Factory;

/// <summary>
/// The join code (L2-005): <c>[version 1][secret, 32 bytes][name, UTF-8]</c> in Crockford base32, followed by
/// 4 characters holding the first 20 bits of SHA-256 over those bytes, in hyphen-separated groups of 4.
/// </summary>
public static class JoinCode
{
    public const byte Version = 1;
    public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int ChecksumChars = 4;
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);

    public static string Encode(string name, byte[] secret)
    {
        if (secret.Length != FactoryService.SecretBytes) throw new ArgumentException("The secret must be 32 bytes.", nameof(secret));
        var payload = new byte[1 + secret.Length + StrictUtf8.GetByteCount(name)];
        payload[0] = Version;
        secret.CopyTo(payload, 1);
        StrictUtf8.GetBytes(name, payload.AsSpan(1 + secret.Length));

        var text = new StringBuilder(ToBase32(payload));
        var checksum = Checksum(payload);
        for (var i = ChecksumChars - 1; i >= 0; i--) text.Append(Alphabet[(checksum >> (5 * i)) & 31]);

        var grouped = new StringBuilder();
        for (var i = 0; i < text.Length; i += 4)
        {
            if (i > 0) grouped.Append('-');
            grouped.Append(text.ToString(i, Math.Min(4, text.Length - i)));
        }
        return grouped.ToString();
    }

    public static bool TryDecode(string? text, out string name, out byte[] secret)
    {
        (name, secret) = ("", []);
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1024) return false;

        var values = new List<int>(text.Length);
        foreach (var raw in text)
        {
            if (raw is ' ' or '-') continue;
            var c = char.ToUpperInvariant(raw) switch { 'O' => '0', 'I' or 'L' => '1', var other => other };
            var value = Alphabet.IndexOf(c);
            if (value < 0) return false;
            values.Add(value);
        }
        if (values.Count <= ChecksumChars) return false;

        var data = values.Count - ChecksumChars;
        var byteCount = data * 5 / 8;
        if (byteCount < 1 + FactoryService.SecretBytes + 1 || (byteCount * 8 + 4) / 5 != data) return false;

        var payload = new byte[byteCount];
        var (buffer, bits, index) = (0, 0, 0);
        for (var i = 0; i < data; i++)
        {
            buffer = (buffer << 5) | values[i];
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                payload[index++] = (byte)(buffer >> bits);
                buffer &= (1 << bits) - 1;
            }
        }
        if (buffer != 0) return false; // padding bits must be zero

        var checksum = 0;
        for (var i = data; i < values.Count; i++) checksum = (checksum << 5) | values[i];
        if (checksum != Checksum(payload) || payload[0] != Version) return false;

        try { name = StrictUtf8.GetString(payload, 1 + FactoryService.SecretBytes, byteCount - 1 - FactoryService.SecretBytes); }
        catch (DecoderFallbackException) { return false; }
        if (string.IsNullOrWhiteSpace(name) || name.Length > FactoryService.MaxName || name != name.Trim()) { name = ""; return false; }

        secret = payload.AsSpan(1, FactoryService.SecretBytes).ToArray();
        return true;
    }

    private static int Checksum(ReadOnlySpan<byte> payload)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(payload, hash);
        return (hash[0] << 12) | (hash[1] << 4) | (hash[2] >> 4);
    }

    private static string ToBase32(ReadOnlySpan<byte> bytes)
    {
        var text = new StringBuilder((bytes.Length * 8 + 4) / 5);
        var (buffer, bits) = (0, 0);
        foreach (var b in bytes)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                text.Append(Alphabet[(buffer >> bits) & 31]);
            }
            buffer &= (1 << bits) - 1;
        }
        if (bits > 0) text.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return text.ToString();
    }
}

/// <summary>At most 5 failed join attempts in 60 s (L2-005 AC5). Successful joins do not count.</summary>
public sealed class JoinAttemptLimiter(TimeProvider time)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    private readonly Lock _gate = new();
    private readonly Queue<DateTimeOffset> _failures = new();

    /// <summary>How long to wait before trying again, or null when an attempt is allowed now.</summary>
    public TimeSpan? RetryAfter()
    {
        var now = time.GetUtcNow();
        lock (_gate)
        {
            while (_failures.TryPeek(out var oldest) && now - oldest >= Window) _failures.Dequeue();
            if (_failures.Count < MaxFailures) return null;
            return TimeSpan.FromSeconds(Math.Ceiling((_failures.Peek() + Window - now).TotalSeconds));
        }
    }

    public void Fail()
    {
        lock (_gate) _failures.Enqueue(time.GetUtcNow());
    }
}
