using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Tutti.Node.Clients;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>The client that started a run, named as its token was then (L2-285 AC8).</summary>
public sealed record WorkflowRunClient(Guid Id, string Name);

/// <summary>What a client sends to start a workflow, already checked for shape.</summary>
public sealed record ClientStart(IReadOnlyDictionary<string, string> Parameters, string BodyHash, string? Key = null, string? CallbackUrl = null, string? CallbackSecret = null, string? ModelTier = null);

public sealed record ClientStarted(WorkflowRun Run, bool Replayed);

/// <summary>A workflow as a client sees it: enough to start it, and none of its steps.</summary>
public sealed record ClientWorkflow(Guid Id, string Title, IReadOnlyList<ClientParameter> Parameters);
public sealed record ClientParameter(string Name, bool Required);

/// <summary>A run as the client that started it sees it (L2-285 AC5): no prompts, results or repositories.</summary>
public sealed record ClientRun(Guid Id, Guid WorkflowId, string Title, string Status, bool Finished, DateTimeOffset CreatedAt, IReadOnlyList<ClientRunStep> Steps,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ClientRunCallback? Callback)
{
    public string Lifecycle => Finished ? "Done" : "Working";
}
public sealed record ClientRunStep(int Step, string Title, string? Kind, string Status)
{
    public string Lifecycle => WorkflowStore.Pending(Status) ? "Working" : "Done";
}
public sealed record ClientRunCallback(string Url, string State);

/// <summary>A run that is over and whose client waits for a callback.</summary>
public sealed record DueRunCallback(Guid RunId, Guid WorkflowId, Guid ClientId, string Title, string Status, string Url, string Secret, Guid DeliveryId, int Attempts, DateTimeOffset EndedAt);

/// <summary>The parameters or the key of a client's start are wrong; <see cref="Errors"/> names each field.</summary>
public sealed class ClientStartException(string title, string? code = null, IReadOnlyDictionary<string, string>? errors = null) : Exception(title)
{
    public string? Code { get; } = code;
    public IReadOnlyDictionary<string, string> Errors { get; } = errors ?? new Dictionary<string, string>();
}

/// <summary>
/// Saved workflows started by client programs (L2-285). A token starts only the workflows on its list, and reads only the
/// runs it started. Each run has one row with its client, idempotency key and callback, saved with the run.
/// </summary>
public sealed class ClientRuns(NodeDatabase database, WorkflowStore store, WorkflowTemplates templates, ClientTokenStore tokens, WorkflowService service, TimeProvider time)
{
    public IReadOnlyList<ClientWorkflow> Allowed(ClientToken client) =>
        [.. client.Workflows.Select(templates.Get).OfType<WorkflowTemplate>()
            .Select(t => new ClientWorkflow(t.Id, t.Definition.Title, Parameters(t.Definition)))
            .OrderBy(w => w.Title, StringComparer.OrdinalIgnoreCase)];

    private static List<ClientParameter> Parameters(WorkflowDefinition definition) =>
        [.. (definition.Parameters ?? []).Select(p => new ClientParameter(p.Name, string.IsNullOrWhiteSpace(p.DefaultValue))),
            .. definition.Cards.SelectMany(c => (c.Parameters ?? []).Select(p => new ClientParameter($"{c.Id}.{p.Name}", string.IsNullOrWhiteSpace(p.DefaultValue))))];

    /// <summary>Starts a workflow for a client, or gives the run its key already started. Null when the token may not start it.</summary>
    public ClientStarted? Start(ClientToken client, Guid workflowId, ClientStart start)
    {
        if (!client.Workflows.Contains(workflowId) || templates.Get(workflowId) is not { } template) return null;
        // A known key is answered first: the owner may have changed the parameters since.
        if (Known(client.Id, start) is { } known) return new(known, true);

        var parameters = Parameters(template.Definition);
        var errors = new Dictionary<string, string>();
        foreach (var (name, value) in start.Parameters)
            if (parameters.All(p => p.Name != name)) errors[$"parameters.{name}"] = "This workflow has no such parameter.";
            else if (string.IsNullOrWhiteSpace(value)) errors[$"parameters.{name}"] = "Enter a value.";
        foreach (var p in parameters.Where(p => p.Required && !start.Parameters.ContainsKey(p.Name)))
            errors[$"parameters.{p.Name}"] = "Required.";
        if (errors.Count > 0) throw new ClientStartException("The parameters are not valid", ClientProblemCodes.WorkflowParametersInvalid, errors);

        WorkflowRun? replayed = null;
        try
        {
            var definition = start.ModelTier is null ? template.Definition : template.Definition with { ModelTier = start.ModelTier };
            var run = service.Start(new WorkflowRequest(Guid.NewGuid(), definition, [.. start.Parameters.Select(Value)], workflowId), new WorkflowOrigin(
                () =>
                {
                    // The owner may have taken the workflow away since the request signed in (AC7).
                    if (tokens.Get(client.Id) is not { Revoked: false } now || !now.Workflows.Contains(workflowId)) throw new NotAllowedException();
                    return replayed = Known(client.Id, start);
                },
                (connection, tx, id) => Save(connection, tx, id, client, workflowId, start)));
            return new(run, replayed is not null);
        }
        catch (NotAllowedException) { return null; }
    }

    private sealed class NotAllowedException : Exception;

    private static WorkflowParameterValue Value(KeyValuePair<string, string> p) => p.Key.Split('.', 2) is [var step, var name]
        ? new(name, p.Value, int.Parse(step, System.Globalization.CultureInfo.InvariantCulture)) : new(p.Key, p.Value);

    private WorkflowRun? Known(Guid clientId, ClientStart start)
    {
        if (start.Key is null) return null;
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT run_id, body_hash FROM workflow_run_clients WHERE client_id = $client AND key = $key;";
        cmd.Parameters.AddWithValue("$client", clientId.ToString());
        cmd.Parameters.AddWithValue("$key", start.Key);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        if (reader.GetString(1) != start.BodyHash)
            throw new ClientStartException("The Idempotency-Key was used for another request", ClientProblemCodes.IdempotencyKeyReused);
        return store.Get(Guid.Parse(reader.GetString(0)));
    }

    private void Save(SqliteConnection connection, SqliteTransaction tx, Guid runId, ClientToken client, Guid workflowId, ClientStart start)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO workflow_run_clients (run_id, client_id, client_name, workflow_id, key, body_hash, callback_url, callback_secret, callback_state, delivery_id)
            VALUES ($run, $client, $name, $workflow, $key, $hash, $url, $secret, $state, $delivery);
            """;
        cmd.Parameters.AddWithValue("$run", runId.ToString());
        cmd.Parameters.AddWithValue("$client", client.Id.ToString());
        cmd.Parameters.AddWithValue("$name", client.Name);
        cmd.Parameters.AddWithValue("$workflow", workflowId.ToString());
        cmd.Parameters.AddWithValue("$key", (object?)start.Key ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$hash", start.BodyHash);
        cmd.Parameters.AddWithValue("$url", (object?)start.CallbackUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$secret", (object?)start.CallbackSecret ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$state", start.CallbackUrl is null ? DBNull.Value : JobCallback.Waiting);
        cmd.Parameters.AddWithValue("$delivery", Guid.NewGuid().ToString());
        cmd.ExecuteNonQuery();
    }

    /// <summary>The run, if this client started it.</summary>
    public ClientRun? Get(Guid clientId, Guid runId)
    {
        Guid workflowId;
        ClientRunCallback? callback;
        using (var connection = database.Open())
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT workflow_id, callback_url, callback_state FROM workflow_run_clients WHERE run_id = $run AND client_id = $client;";
            cmd.Parameters.AddWithValue("$run", runId.ToString());
            cmd.Parameters.AddWithValue("$client", clientId.ToString());
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return null;
            workflowId = Guid.Parse(reader.GetString(0));
            callback = reader.IsDBNull(1) ? null : new(reader.GetString(1), reader.GetString(2));
        }
        if (store.Get(runId) is not { } run) return null;
        var states = run.Jobs.Select(j => (j.CardId, j.Status)).Concat((run.Pauses ?? []).Select(p => (p.CardId, p.Status)))
            .Concat((run.SubRuns ?? []).Select(s => (s.CardId, s.Status))).ToDictionary();
        return new(runId, workflowId, run.Definition.Title, run.Status, !run.HasPendingWork, run.CreatedAt,
            [.. run.Definition.Cards.Select(c => new ClientRunStep(c.Id, c.Title, c.Kind, states.GetValueOrDefault(c.Id, "Queued")))], callback);
    }

    /// <summary>The runs that are over and whose callback is to be sent now.</summary>
    internal List<DueRunCallback> Due(DateTimeOffset now)
    {
        var waiting = new List<(Guid Run, Guid Workflow, Guid Client, string Url, string Secret, Guid Delivery, int Attempts)>();
        using (var connection = database.Open())
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT run_id, workflow_id, client_id, callback_url, callback_secret, delivery_id, callback_attempts FROM workflow_run_clients
                WHERE callback_state IN ('waiting', 'retrying') AND (callback_next_at IS NULL OR callback_next_at <= $now);
                """;
            cmd.Parameters.AddWithValue("$now", now.ToUnixTimeMilliseconds());
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                waiting.Add((Guid.Parse(reader.GetString(0)), Guid.Parse(reader.GetString(1)), Guid.Parse(reader.GetString(2)), reader.GetString(3),
                    reader.GetString(4), Guid.Parse(reader.GetString(5)), reader.GetInt32(6)));
        }
        var due = new List<DueRunCallback>();
        foreach (var w in waiting)
            if (store.Get(w.Run) is { HasPendingWork: false } run)
                due.Add(new(w.Run, w.Workflow, w.Client, run.Definition.Title, run.Status, w.Url, w.Secret, w.Delivery, w.Attempts, now));
        return due;
    }

    /// <summary>Keeps the outcome of one try, unless the run was resumed meanwhile and owes a new callback.</summary>
    internal void Tried(DueRunCallback due, string state, int attempts, DateTimeOffset? next)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE workflow_run_clients SET callback_state = $state, callback_attempts = $attempts, callback_next_at = $next
            WHERE run_id = $run AND delivery_id = $delivery;
            """;
        cmd.Parameters.AddWithValue("$state", state);
        cmd.Parameters.AddWithValue("$attempts", attempts);
        cmd.Parameters.AddWithValue("$next", (object?)next?.ToUnixTimeMilliseconds() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$run", due.RunId.ToString());
        cmd.Parameters.AddWithValue("$delivery", due.DeliveryId.ToString());
        cmd.ExecuteNonQuery();
    }

    /// <summary>A resumed run ends again, so its client is called again, as a new delivery (AC4).</summary>
    internal static void Reopen(SqliteConnection connection, SqliteTransaction tx, Guid runId)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE workflow_run_clients SET callback_state = 'waiting', callback_attempts = 0, callback_next_at = NULL, delivery_id = $delivery
            WHERE run_id = $run AND callback_url IS NOT NULL;
            """;
        cmd.Parameters.AddWithValue("$run", runId.ToString());
        cmd.Parameters.AddWithValue("$delivery", Guid.NewGuid().ToString());
        cmd.ExecuteNonQuery();
    }
}
