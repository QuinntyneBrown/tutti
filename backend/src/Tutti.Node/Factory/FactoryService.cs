using System.Security.Cryptography;
using System.Text.Json;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Factory;

/// <summary>The outcome of creating a factory: the membership, the invalid fields, or a conflict.</summary>
public sealed record CreateFactoryResult(FactoryMembership? Membership, Dictionary<string, string[]> Errors, bool Conflict)
{
    public static CreateFactoryResult Invalid(string message) => new(null, new() { ["name"] = [message] }, false);
}

/// <summary>
/// Creates the factory and restores it after a restart (L2-004). The secret goes only to the credential store;
/// the database keeps the factory ID, the name and the name of the secret's entry.
/// </summary>
public sealed class FactoryService(NodeDatabase database, ISecretStore secrets, CurrentFactory current, TimeProvider time, ILogger<FactoryService> logger)
{
    public const int MaxName = 64;
    public const int SecretBytes = 32;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>The factory ID: the first 16 bytes of HKDF-SHA256(secret, info "tutti-factory-id").</summary>
    public static Guid DeriveId(ReadOnlySpan<byte> secret)
    {
        Span<byte> id = stackalloc byte[16];
        HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, id, salt: [], info: "tutti-factory-id"u8);
        return new Guid(id);
    }

    public static string EntryFor(Guid factoryId) => $"factory-{factoryId}";

    /// <summary>Validates a <c>{ "name": ... }</c> body; returns the trimmed name or the field errors.</summary>
    public static (string? Name, Dictionary<string, string[]> Errors) ParseName(JsonElement root)
    {
        var errors = new Dictionary<string, string[]>();
        if (root.ValueKind != JsonValueKind.Object) return (null, new() { ["name"] = ["The body must be a JSON object with a name."] });
        foreach (var p in root.EnumerateObject())
            if (p.Name != "name") errors[p.Name] = ["Unknown property."];
        string? name = null;
        if (!root.TryGetProperty("name", out var value) || value.ValueKind == JsonValueKind.Null) errors["name"] = ["Required."];
        else if (value.ValueKind != JsonValueKind.String) errors["name"] = ["Must be text."];
        else
        {
            var raw = value.GetString()!;
            if (string.IsNullOrWhiteSpace(raw)) errors["name"] = ["Required."];
            else if (raw.Trim().Length > MaxName) errors["name"] = [$"Must be at most {MaxName} characters."];
            else name = raw.Trim();
        }
        return errors.Count == 0 ? (name, errors) : (null, errors);
    }

    /// <summary>Creates the factory. Throws <see cref="SecretStoreException"/> when the credential store fails.</summary>
    public Task<CreateFactoryResult> CreateAsync(string name, CancellationToken cancellationToken) =>
        BecomeMemberAsync(name, RandomNumberGenerator.GetBytes(SecretBytes), "Created", cancellationToken);

    /// <summary>Joins the factory a join code names (L2-005), storing its secret as creating does.</summary>
    public Task<CreateFactoryResult> JoinAsync(string name, byte[] secret, CancellationToken cancellationToken) =>
        BecomeMemberAsync(name, secret, "Joined", cancellationToken);

    private async Task<CreateFactoryResult> BecomeMemberAsync(string name, byte[] secret, string verb, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            // L2-007 AC3: a node whose secret changed may join again; that replaces its old membership.
            if (current.Membership is not null && current.SecretChanged) await ForgetAsync(cancellationToken);
            if (current.Membership is not null || ReadRow() is not null) return new(null, [], Conflict: true);

            var factoryId = DeriveId(secret);
            var entry = EntryFor(factoryId);
            // The secret is written first, so a stored row never points at a missing secret.
            await secrets.WriteAsync(entry, secret, cancellationToken);
            try
            {
                InsertRow(factoryId, name, entry);
            }
            catch
            {
                await secrets.DeleteAsync(entry, CancellationToken.None);
                throw;
            }

            var membership = new FactoryMembership(factoryId, name, secret);
            current.Set(membership);
            logger.LogInformation("{Verb} factory {FactoryName} ({FactoryId})", verb, name, factoryId);
            return new(membership, [], false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Leaves the factory (L2-006): deletes the secrets and the row and clears the membership, which ends presence.</summary>
    public async Task LeaveAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try { await ForgetAsync(cancellationToken); }
        finally { _gate.Release(); }
    }

    /// <summary>Removes the stored membership and its secrets.</summary>
    private async Task ForgetAsync(CancellationToken cancellationToken)
    {
        if (ReadRow() is { } row)
        {
            await secrets.DeleteAsync(row.Entry, cancellationToken);
            if (row.PreviousEntry is not null) await secrets.DeleteAsync(row.PreviousEntry, cancellationToken);
            using var connection = database.Open();
            NodeDatabase.Execute(connection, "DELETE FROM factory_membership;");
        }
        current.Clear();
    }

    /// <summary>
    /// Stores a rotated secret (L2-007): the new secret goes to the credential store, the row moves the current key to
    /// previous, and the secret before that is deleted. Returns the new membership; the caller switches keys.
    /// </summary>
    public async Task<FactoryMembership> StoreRotationAsync(FactoryMembership from, byte[] newSecret, long epoch, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var row = ReadRow() ?? throw new InvalidOperationException("Not in a factory.");
            var factoryId = DeriveId(newSecret);
            var entry = EntryFor(factoryId);
            await secrets.WriteAsync(entry, newSecret, cancellationToken);

            using (var connection = database.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    UPDATE factory_membership
                    SET factory_id = $id, secret_entry = $entry, previous_factory_id = $previousId, previous_entry = $previousEntry, epoch = $epoch
                    WHERE singleton = 1;
                    """;
                command.Parameters.AddWithValue("$id", factoryId.ToString());
                command.Parameters.AddWithValue("$entry", entry);
                command.Parameters.AddWithValue("$previousId", row.FactoryId.ToString());
                command.Parameters.AddWithValue("$previousEntry", row.Entry);
                command.Parameters.AddWithValue("$epoch", epoch);
                command.ExecuteNonQuery();
            }
            if (row.PreviousEntry is not null && row.PreviousEntry != entry)
            {
                try { await secrets.DeleteAsync(row.PreviousEntry, cancellationToken); }
                catch (SecretStoreException ex) { logger.LogWarning("Could not delete an old factory secret {Entry}: {Error}", row.PreviousEntry, ex.Message); }
            }

            return new FactoryMembership(factoryId, from.Name, newSecret) { Epoch = epoch, RetiredFactoryId = from.FactoryId, RetiredSecret = from.Secret };
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>A peer said this node's key is retired (L2-007 AC3): remember it across restarts.</summary>
    public void MarkSecretChanged()
    {
        using var connection = database.Open();
        NodeDatabase.Execute(connection, "UPDATE factory_membership SET secret_changed = 1;");
        current.MarkSecretChanged();
    }

    /// <summary>Rejoins the stored factory after a restart, if its secret is still in the credential store.</summary>
    public async Task<FactoryMembership?> RestoreAsync(CancellationToken cancellationToken)
    {
        if (ReadRow() is not { } row) return null;
        var (factoryId, name, entry) = (row.FactoryId, row.Name, row.Entry);

        byte[]? secret;
        try { secret = await secrets.ReadAsync(entry, cancellationToken); }
        catch (SecretStoreException ex)
        {
            logger.LogError("The factory secret {Entry} could not be read: {Error}. This computer stays out of factory {FactoryId}.", entry, ex.Message, factoryId);
            return null;
        }
        if (secret is null || secret.Length != SecretBytes || DeriveId(secret) != factoryId)
        {
            logger.LogError("The factory secret {Entry} is missing from the credential store or does not match. This computer stays out of factory {FactoryId}; "
                + "join it again with a join code, or create a factory.", entry, factoryId);
            // 091: without its secret the membership can never be restored, so the row goes too; a stale row would answer
            // 409 to every create and join while GET /api/factory says 404.
            await _gate.WaitAsync(cancellationToken);
            try
            {
                if (current.Membership is null)
                {
                    try { await ForgetAsync(cancellationToken); }
                    catch (Exception ex) when (ex is SecretStoreException or IOException or UnauthorizedAccessException)
                    {
                        logger.LogWarning("Could not delete the old factory secrets: {Error}", ex.Message);
                        current.Clear();
                        using var connection = database.Open();
                        NodeDatabase.Execute(connection, "DELETE FROM factory_membership;");
                    }
                }
            }
            finally { _gate.Release(); }
            return null;
        }

        byte[]? previous = null;
        if (row.PreviousEntry is not null && row.PreviousFactoryId is { } previousId)
        {
            try { previous = await secrets.ReadAsync(row.PreviousEntry, cancellationToken); }
            catch (SecretStoreException) { }
            if (previous is not null && DeriveId(previous) != previousId) previous = null;
        }

        var membership = new FactoryMembership(factoryId, name, secret)
        {
            Epoch = row.Epoch,
            RetiredFactoryId = previous is null ? null : row.PreviousFactoryId,
            RetiredSecret = previous,
        };
        current.Set(membership);
        if (row.SecretChanged) current.MarkSecretChanged();
        logger.LogInformation("Rejoined factory {FactoryName} ({FactoryId})", name, factoryId);
        return membership;
    }

    private sealed record Row(Guid FactoryId, string Name, string Entry, Guid? PreviousFactoryId, string? PreviousEntry, long Epoch, bool SecretChanged);

    private Row? ReadRow()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT factory_id, name, secret_entry, previous_factory_id, previous_entry, epoch, secret_changed
            FROM factory_membership WHERE singleton = 1;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new Row(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2),
            reader.IsDBNull(3) ? null : Guid.Parse(reader.GetString(3)), reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.GetInt64(5), reader.GetInt64(6) != 0);
    }

    private void InsertRow(Guid factoryId, string name, string entry)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO factory_membership (singleton, factory_id, name, secret_entry, created_at)
            VALUES (1, $id, $name, $entry, $at);
            """;
        command.Parameters.AddWithValue("$id", factoryId.ToString());
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$entry", entry);
        command.Parameters.AddWithValue("$at", time.GetUtcNow().ToUnixTimeMilliseconds());
        command.ExecuteNonQuery();
    }
}

/// <summary>Rejoins the stored factory at start-up (L2-004).</summary>
public sealed class FactoryRestore(FactoryService factories, CurrentNode node, ILogger<FactoryRestore> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (node.Identity is null) return; // storage is unavailable: nothing to restore from
        try { await factories.RestoreAsync(stoppingToken); }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (Exception ex) { logger.LogError("Could not restore the factory: {Error}", ex.Message); }
    }
}
