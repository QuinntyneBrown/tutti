using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Tutti.Node.Storage;

namespace Tutti.Node.Clients;

/// <summary>A tablet the owner paired (L2-304), as Settings shows it: never its cookie.</summary>
public sealed record PairedTablet(Guid Id, string Name, DateTimeOffset PairedAt, DateTimeOffset? LastUsedAt);

/// <summary>A code to type on a tablet. It works once, until it expires.</summary>
public sealed record PairingCode(string Code, DateTimeOffset ExpiresAt);

/// <summary>
/// The tablets that may use tablet mode over the home network (L2-304), in the node database, and the code that pairs
/// the next one, in memory only. A tablet is known by a cookie of 32 random bytes; only its SHA-256 hash is kept.
/// </summary>
public sealed class PairedTablets(NodeDatabase database, TimeProvider time)
{
    public const int MaxName = 64;
    public const int MaxWrongCodes = 5;
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, CancellationTokenSource> _open = [];
    private PairingCode? _code;
    private int _wrongCodes;

    /// <summary>The code that still works, or null.</summary>
    public PairingCode? CurrentCode
    {
        get { lock (_gate) return _code is { } code && code.ExpiresAt > time.GetUtcNow() ? code : null; }
    }

    /// <summary>Makes a code. The one before it stops working.</summary>
    public PairingCode NewCode()
    {
        lock (_gate)
        {
            _wrongCodes = 0;
            return _code = new PairingCode(RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture), time.GetUtcNow() + CodeLifetime);
        }
    }

    public void EndCode()
    {
        lock (_gate) _code = null;
    }

    /// <summary>
    /// Pairs a tablet when the code is right, and returns what its cookie holds. Null when there is no code or it is
    /// wrong. The code ends when it is used, and after <see cref="MaxWrongCodes"/> wrong ones.
    /// </summary>
    public string? Pair(string code, string name)
    {
        lock (_gate)
        {
            if (CurrentCode is not { } current) return null;
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(current.Code)))
            {
                if (++_wrongCodes >= MaxWrongCodes) _code = null;
                return null;
            }

            var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO paired_tablets (id, name, hash, paired_at) VALUES ($id, $name, $hash, $now)";
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$hash", Hash(secret));
            command.Parameters.AddWithValue("$now", time.GetUtcNow().ToUnixTimeMilliseconds());
            command.ExecuteNonQuery();
            _code = null;
            return secret;
        }
    }

    /// <summary>Every paired tablet, newest first.</summary>
    public IReadOnlyList<PairedTablet> List()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, paired_at, last_used_at FROM paired_tablets ORDER BY paired_at DESC, rowid DESC";
        using var reader = command.ExecuteReader();
        var tablets = new List<PairedTablet>();
        while (reader.Read())
            tablets.Add(new PairedTablet(Guid.Parse(reader.GetString(0)), reader.GetString(1), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2)),
                reader.IsDBNull(3) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3))));
        return tablets;
    }

    /// <summary>
    /// Which tablet a cookie belongs to. <paramref name="ended"/> fires when that tablet is removed or
    /// <see cref="EndRequests"/> is called, so that what it holds open ends.
    /// </summary>
    public bool Recognize([NotNullWhen(true)] string? secret, out Guid id, out CancellationToken ended)
    {
        id = default;
        ended = default;
        if (secret is not { Length: 43 }) return false;
        lock (_gate)
        {
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT id FROM paired_tablets WHERE hash = $hash";
            command.Parameters.AddWithValue("$hash", Hash(secret));
            if (command.ExecuteScalar() is not string found) return false;
            id = Guid.Parse(found);
            if (!_open.TryGetValue(id, out var source)) _open[id] = source = new CancellationTokenSource();
            ended = source.Token;
            return true;
        }
    }

    /// <summary>Records a use of the tablet, at most once a minute. True when the time was written.</summary>
    public bool Touch(Guid id)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE paired_tablets SET last_used_at = $now WHERE id = $id AND (last_used_at IS NULL OR last_used_at <= $now - 60000)";
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$now", time.GetUtcNow().ToUnixTimeMilliseconds());
        return command.ExecuteNonQuery() > 0;
    }

    /// <summary>Forgets a tablet and ends what it holds open. False when it is not known.</summary>
    public bool Remove(Guid id)
    {
        CancellationTokenSource? open;
        lock (_gate)
        {
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM paired_tablets WHERE id = $id";
            command.Parameters.AddWithValue("$id", id.ToString());
            if (command.ExecuteNonQuery() == 0) return false;
            _open.Remove(id, out open);
        }
        open?.Cancel();
        return true;
    }

    /// <summary>Ends the code and what every tablet holds open: home network access was turned off.</summary>
    public void EndRequests()
    {
        List<CancellationTokenSource> open;
        lock (_gate)
        {
            _code = null;
            open = [.. _open.Values];
            _open.Clear();
        }
        foreach (var source in open) source.Cancel();
    }

    /// <summary>Trims a tablet's name and drops control characters. "Tablet" when nothing is left.</summary>
    public static string NormalizeName(string? name)
    {
        var text = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return text.Length switch { 0 => "Tablet", > MaxName => text[..MaxName].Trim(), _ => text };
    }

    private static string Hash(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
