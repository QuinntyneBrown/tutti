using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;
using Tutti.Station.Messages;

namespace Tutti.Node.Telemetry;

public sealed class OperatorGrant
{
    public string KeyVariable { get; set; } = "";
    public string[] Commands { get; set; } = [];
}

public interface ICommandHandler
{
    bool Valid(string command, JsonElement parameters);
    Task ExecuteAsync(string command, JsonElement parameters, CancellationToken cancellation);
}

public sealed record CommandState(Guid Id, string Command, string Status, long AcceptedMs, long? FinishedMs,
    Guid? JobId = null, Guid? NetworkId = null);

public sealed class CommandSlot(TelemetryOptions options, IAppDataPaths paths, TimeProvider clock,
    IEnumerable<ICommandHandler> handlers) : ICommandReceiver
{
    readonly Lock gate = new();
    volatile CommandState? current;
    public CommandState? Current => current;
    public event Action<CommandState>? Failed;

    public void Receive(SpacePacket packet, IPEndPoint sender, TelemetryLink link, CancellationToken stopping)
    {
        try { Admit(packet, sender, link, stopping); }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or FormatException)
        {
            // JSON can contain an undecodable escaped string, even in a property name.
        }
    }

    void Admit(SpacePacket packet, IPEndPoint sender, TelemetryLink link, CancellationToken stopping)
    {
        var body = packet.Body;
        if (!body.TryGetProperty("id", out var request) || request.ValueKind != JsonValueKind.String ||
            !request.TryGetGuid(out var id) || id == Guid.Empty) return;
        void Reply(string status) => link.Send(22, clock.GetUtcNow().ToUnixTimeMilliseconds(), new CommandResponseMessage(id.ToString(), status), sender);
        try
        {
            if (body.GetPropertyCount() != 5 ||
                !body.TryGetProperty("parameters", out var args) || args.ValueKind != JsonValueKind.Object ||
                !Name(body, "operator", out var user) || !Name(body, "command", out var command))
            {
                Reply("Invalid");
                return;
            }
            if (!options.Operators.TryGetValue(user, out var grant) || !Authenticated(packet, user, id, command, args, grant))
            {
                Reply("Unauthorized");
                return;
            }
            var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
            if (packet.UtcMs < now - 30000 || packet.UtcMs > now + 30000) { Reply("Expired"); return; }
            lock (gate)
            {
                if (!Remember(id)) { Reply("Duplicate"); return; }
                if (!grant.Commands.Contains(command)) { Reply("Forbidden"); return; }
                if (current is { FinishedMs: null }) { Reply("Busy"); return; }
                var handler = handlers.FirstOrDefault(h => h.Valid(command, args));
                if (handler == null) { Reply("Invalid"); return; }
                Guid? Related(string name) => args.TryGetProperty(name, out var field) &&
                    field.ValueKind == JsonValueKind.String && field.TryGetGuid(out var value) ? value : null;
                current = new(id, command, "Accepted", now, null, Related("jobId"), Related("networkId"));
                Reply("Accepted");
                _ = Task.Run(() => RunAsync(handler, command, args, Reply, stopping));
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or FormatException)
        {
            Reply("Invalid");
        }
        catch (SqliteException) { Reply("Unavailable"); }
    }

    static bool Name(JsonElement body, string property, out string value)
    {
        value = body.TryGetProperty(property, out var field) && field.ValueKind == JsonValueKind.String
            ? field.GetString()! : "";
        return value.Length is > 0 and <= 64 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
    }

    static bool Authenticated(SpacePacket packet, string user, Guid id, string command, JsonElement args, OperatorGrant grant)
    {
        if (string.IsNullOrEmpty(grant.KeyVariable) ||
            Environment.GetEnvironmentVariable(grant.KeyVariable) is not string secret ||
            !packet.Body.TryGetProperty("mac", out var field) || field.ValueKind != JsonValueKind.String ||
            !field.TryGetBytesFromBase64(out var mac)) return false;
        Span<byte> key = stackalloc byte[32];
        if (!Convert.TryFromBase64String(secret, key, out int size) || size != key.Length) return false;
        var text = FormattableString.Invariant($"tutti-command-v1\n{packet.Node}\n{packet.Sequence}\n{packet.UtcMs}\n{user}\n{id}\n{command}\n{args.GetRawText()}");
        return CryptographicOperations.FixedTimeEquals(mac, HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(text)));
    }

    // Retain IDs across restarts. A crash after reservation cannot repeat an operation.
    bool Remember(Guid id)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(paths.DataDirectory, "commands.db"), Pooling = false, DefaultTimeout = 1
        }.ToString());
        db.Open();
        using var sql = db.CreateCommand();
        sql.CommandText = "CREATE TABLE IF NOT EXISTS received(id TEXT PRIMARY KEY)";
        sql.ExecuteNonQuery();
        sql.CommandText = "INSERT OR IGNORE INTO received VALUES ($id)";
        sql.Parameters.AddWithValue("$id", id);
        return sql.ExecuteNonQuery() == 1;
    }

    async Task RunAsync(ICommandHandler handler, string command, JsonElement args, Action<string> reply, CancellationToken stopping)
    {
        string status;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(options.CommandTimeoutSeconds, 1, 86400)), clock);
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, timeout.Token);
            linked.Token.ThrowIfCancellationRequested();
            await handler.ExecuteAsync(command, args, linked.Token);
            status = "Completed";
        }
        catch (OperationCanceledException) { status = timeout.IsCancellationRequested ? "TimedOut" : "Cancelled"; }
        catch (Exception) { status = "Failed"; }
        CommandState terminal;
        lock (gate)
        {
            terminal = current! with { Status = status, FinishedMs = clock.GetUtcNow().ToUnixTimeMilliseconds() };
            current = terminal;
            reply(status);
        }
        if (status is "Failed" or "TimedOut") Failed?.Invoke(terminal);
    }
}
