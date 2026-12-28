using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;

namespace Tutti.Node.Clients;

/// <summary>
/// A client token as the owner sees it (L2-059): never the token itself or its hash. A client is any outside
/// program holding a token; Tutti knows it only by the name the owner gave the token.
/// </summary>
public sealed record ClientToken(
    Guid Id,
    string Name,
    string Prefix,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? RevokedAt,
    IReadOnlyList<string> AllowedOrigins,
    IReadOnlyList<Guid> Workflows,
    IReadOnlyList<Guid>? JobTemplates = null)
{
    public bool Revoked => RevokedAt is not null;
    public IReadOnlyList<Guid> AllowedJobTemplates => JobTemplates ?? [];
}

/// <summary>The outcome of creating a token: the token and its secret, shown once, or why it was refused.</summary>
public sealed record CreatedClientToken(ClientToken? Token, string? Secret, ClientTokenRefusal? Refusal);

public enum ClientTokenRefusal { NameTaken, Limit, NotFound, Revoked }

/// <summary>The outcome of a rename (L2-061): the renamed token, or why it was refused.</summary>
public sealed record RenamedClientToken(ClientToken? Token, ClientTokenRefusal? Refusal);

/// <summary>
/// This computer's client tokens (L2-059), in the node database. A token is <c>tutti_</c> and 43 base64url
/// characters (32 random bytes). Only its SHA-256 hash and its first 4 characters after <c>tutti_</c> (its prefix)
/// are kept, and tokens never leave this computer.
/// </summary>
public sealed class ClientTokenStore(NodeDatabase database, TimeProvider time)
{
    public const string Scheme = "tutti_";
    public const int MaxName = 64;
    public const int MaxActive = 50;
    public const int PrefixLength = 4;

    private readonly Lock _gate = new();

    /// <summary>A new token from a cryptographic random source.</summary>
    public static string NewSecret() => Scheme + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    /// <summary>The lower-case hex SHA-256 of a token: what the database keeps.</summary>
    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>The most web app origins one token may list (L2-078).</summary>
    public const int MaxOrigins = 10;

    /// <summary>
    /// A web app origin as a browser sends it in <c>Origin</c> (L2-078): <c>http</c> or <c>https</c>, a host and an optional
    /// port, in lower case, with a default port and a trailing <c>/</c> dropped. Null for anything else: no scheme, a path,
    /// a query, a fragment, user info or <c>*</c>.
    /// </summary>
    public static string? NormalizeOrigin(string? origin)
    {
        var text = origin?.Trim();
        if (string.IsNullOrEmpty(text) || text.Contains('*') || text.Any(char.IsWhiteSpace)) return null;
        if (text.EndsWith('/')) text = text[..^1];
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
        if (uri.Host.Length == 0 || uri.UserInfo.Length > 0 || uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0) return null;
        // The text after the authority must be empty: "https://a.local/" was trimmed above, "https://a.local/x" is a path.
        var authority = text[(uri.Scheme.Length + 3)..];
        if (authority.Contains('/') || authority.Contains('?') || authority.Contains('#')) return null;
        var host = uri.HostNameType == UriHostNameType.IPv6 ? $"[{uri.IdnHost.Trim('[', ']')}]" : uri.IdnHost.ToLowerInvariant();
        return uri.IsDefaultPort ? $"{uri.Scheme}://{host}" : $"{uri.Scheme}://{host}:{uri.Port}";
    }

    /// <summary>Whether any active token lists the origin (already normalized): the rule for a preflight (L2-078).</summary>
    public bool AnyActiveAllows(string origin) => List().Any(t => !t.Revoked && t.AllowedOrigins.Contains(origin, StringComparer.Ordinal));

    /// <summary>Trims a name and checks it: 1-64 characters. Returns null when it is not valid.</summary>
    public static string? NormalizeName(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxName ? null : trimmed;
    }

    /// <summary>Every token of this computer, newest first; revoked tokens stay listed.</summary>
    public IReadOnlyList<ClientToken> List()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM client_tokens ORDER BY created_at DESC, rowid DESC";
        return Read(command);
    }

    public ClientToken? Get(Guid id)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM client_tokens WHERE id = $id";
        command.Parameters.AddWithValue("$id", id.ToString());
        return Read(command).SingleOrDefault();
    }

    /// <summary>
    /// Makes a token for a client called <paramref name="name"/> (already normalized). Refused when an active token has the
    /// same name, ignoring case, or when this computer already has <see cref="MaxActive"/> active tokens.
    /// </summary>
    public CreatedClientToken Create(string name, IReadOnlyList<string>? origins = null, IReadOnlyList<Guid>? workflows = null, IReadOnlyList<Guid>? jobTemplates = null)
    {
        lock (_gate)
        {
            var active = List().Where(t => !t.Revoked).ToList();
            if (active.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
                return new(null, null, ClientTokenRefusal.NameTaken);
            if (active.Count >= MaxActive) return new(null, null, ClientTokenRefusal.Limit);

            var secret = NewSecret();
            var token = new ClientToken(Guid.NewGuid(), name, secret.Substring(Scheme.Length, PrefixLength), time.GetUtcNow(), null, null, origins ?? [], workflows ?? [], jobTemplates ?? []);
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO client_tokens (id, name, hash, prefix, created_at, allowed_origins, workflows, job_templates)
                VALUES ($id, $name, $hash, $prefix, $created, $origins, $workflows, $jobTemplates)
                """;
            command.Parameters.AddWithValue("$origins", JsonSerializer.Serialize(token.AllowedOrigins));
            command.Parameters.AddWithValue("$workflows", JsonSerializer.Serialize(token.Workflows));
            command.Parameters.AddWithValue("$jobTemplates", JsonSerializer.Serialize(token.AllowedJobTemplates));
            command.Parameters.AddWithValue("$id", token.Id.ToString());
            command.Parameters.AddWithValue("$name", token.Name);
            command.Parameters.AddWithValue("$hash", Hash(secret));
            command.Parameters.AddWithValue("$prefix", token.Prefix);
            command.Parameters.AddWithValue("$created", token.CreatedAt.ToUnixTimeMilliseconds());
            command.ExecuteNonQuery();
            return new(token, secret, null);
        }
    }

    /// <summary>
    /// Renames a token (L2-061). The token itself does not change. Refused for an unknown or revoked token, and when another
    /// active token has the name, ignoring case; a token may change the case of its own name.
    /// </summary>
    public RenamedClientToken Rename(Guid id, string name) => Update(id, name, null);

    /// <summary>
    /// Changes a token's name, its web app origins (L2-078, already normalized) and the saved workflows it may start (L2-285);
    /// null leaves one as it is. Refused as <see cref="Rename"/> is. The next request is checked against the change, since
    /// nothing caches it.
    /// </summary>
    public RenamedClientToken Update(Guid id, string? name, IReadOnlyList<string>? origins, IReadOnlyList<Guid>? workflows = null, IReadOnlyList<Guid>? jobTemplates = null)
    {
        lock (_gate)
        {
            var all = List();
            var token = all.FirstOrDefault(t => t.Id == id);
            if (token is null) return new(null, ClientTokenRefusal.NotFound);
            if (token.Revoked) return new(null, ClientTokenRefusal.Revoked);
            if (name is not null && all.Any(t => t.Id != id && !t.Revoked && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
                return new(null, ClientTokenRefusal.NameTaken);
            var updated = token with { Name = name ?? token.Name, AllowedOrigins = origins ?? token.AllowedOrigins, Workflows = workflows ?? token.Workflows, JobTemplates = jobTemplates ?? token.AllowedJobTemplates };
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE client_tokens SET name = $name, allowed_origins = $origins, workflows = $workflows, job_templates = $jobTemplates WHERE id = $id";
            command.Parameters.AddWithValue("$id", id.ToString());
            command.Parameters.AddWithValue("$name", updated.Name);
            command.Parameters.AddWithValue("$origins", JsonSerializer.Serialize(updated.AllowedOrigins));
            command.Parameters.AddWithValue("$workflows", JsonSerializer.Serialize(updated.Workflows));
            command.Parameters.AddWithValue("$jobTemplates", JsonSerializer.Serialize(updated.AllowedJobTemplates));
            command.ExecuteNonQuery();
            return new(updated, null);
        }
    }

    /// <summary>
    /// Revokes a token (L2-061): the next request that carries it is refused, since nothing caches tokens. The token stays
    /// listed with the date it was revoked; revoking it again keeps that date. Null for an unknown token.
    /// </summary>
    public ClientToken? Revoke(Guid id)
    {
        lock (_gate)
        {
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE client_tokens SET revoked_at = $now WHERE id = $id AND revoked_at IS NULL";
            command.Parameters.AddWithValue("$id", id.ToString());
            command.Parameters.AddWithValue("$now", time.GetUtcNow().ToUnixTimeMilliseconds());
            command.ExecuteNonQuery();
            return Get(id);
        }
    }

    /// <summary>
    /// The active token a client sent, or null (L2-060). Candidates are found by prefix and their hashes compared in
    /// constant time, so the time taken says nothing about how close a guess was.
    /// </summary>
    public ClientToken? Authenticate(string token)
    {
        if (!LooksLikeToken(token)) return null;
        var hash = Convert.FromHexString(Hash(token));
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns}, hash FROM client_tokens WHERE prefix = $prefix AND revoked_at IS NULL";
        command.Parameters.AddWithValue("$prefix", token.Substring(Scheme.Length, PrefixLength));
        using var reader = command.ExecuteReader();
        ClientToken? found = null;
        while (reader.Read())
            if (CryptographicOperations.FixedTimeEquals(Convert.FromHexString(reader.GetString(9)), hash)) found = ReadOne(reader);
        return found;
    }

    /// <summary>Whether a string has the shape of a client token: <c>tutti_</c> and 43 base64url characters.</summary>
    public static bool LooksLikeToken(string? token) =>
        token is { Length: 49 } && token.StartsWith(Scheme, StringComparison.Ordinal)
        && token.AsSpan(Scheme.Length).IndexOfAnyExcept(Base64UrlChars) < 0;

    private static readonly System.Buffers.SearchValues<char> Base64UrlChars =
        System.Buffers.SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

    /// <summary>Records a use of the token, at most once a minute (L2-060). True when the time was written.</summary>
    public bool Touch(Guid id)
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE client_tokens SET last_used_at = $now WHERE id = $id AND (last_used_at IS NULL OR last_used_at <= $now - 60000)";
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$now", now);
        return command.ExecuteNonQuery() > 0;
    }

    private const string Columns = "id, name, prefix, created_at, last_used_at, revoked_at, allowed_origins, workflows, job_templates";

    private static List<ClientToken> Read(SqliteCommand command)
    {
        var tokens = new List<ClientToken>();
        using var reader = command.ExecuteReader();
        while (reader.Read()) tokens.Add(ReadOne(reader));
        return tokens;
    }

    private static ClientToken ReadOne(SqliteDataReader reader) => new(
        Guid.Parse(reader.GetString(0)),
        reader.GetString(1),
        reader.GetString(2),
        DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)),
        reader.IsDBNull(4) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(4)),
        reader.IsDBNull(5) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5)),
        JsonSerializer.Deserialize<string[]>(reader.GetString(6)) ?? [],
        JsonSerializer.Deserialize<Guid[]>(reader.GetString(7)) ?? [],
        JsonSerializer.Deserialize<Guid[]>(reader.GetString(8)) ?? []);
}
