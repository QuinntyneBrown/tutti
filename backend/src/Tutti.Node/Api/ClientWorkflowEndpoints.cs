using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

/// <summary>
/// The routes with which a client starts the saved workflows that the owner chose for its token, and follows those runs
/// (L2-285). The owner's workflow routes stay closed to tokens.
/// </summary>
public static class ClientWorkflowEndpoints
{
    private static readonly TimeSpan Look = TimeSpan.FromSeconds(1);

    public static RouteGroupBuilder MapClientWorkflowEndpoints(this RouteGroupBuilder api)
    {
        var client = api.MapGroup("/client");
        client.AddEndpointFilter(async (context, next) => context.HttpContext.Client() is null
            ? Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign in with a client token", detail: "Send the token as Authorization: Bearer <token>.")
            : await next(context));

        client.MapGet("/workflows", (HttpContext context, ClientRuns runs) => Results.Ok(runs.Allowed(context.Client()!)));

        client.MapPost("/workflows/{id:guid}/runs", async (HttpContext context, Guid id, ClientRuns runs, NodeHealth health) =>
        {
            if (health.Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");
            string? key = null;
            if (context.Request.Headers.TryGetValue(IdempotencyKeys.Header, out var keys) && !IdempotencyKeys.IsValid(key = keys.ToString()))
                return Invalid(new() { [IdempotencyKeys.Header] = ["Use 1 to 128 characters: letters, digits and . _ : -"] }, ClientProblemCodes.IdempotencyKeyInvalid);
            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var (start, errors, code) = Read(document!.RootElement, id, key);
                if (start is null) return Invalid(errors, code);
                try
                {
                    if (runs.Start(context.Client()!, id, start) is not { } started) return NotFound("Workflow not found", $"This token can start no workflow {id}.");
                    if (started.Replayed) context.Response.Headers[IdempotencyKeys.ReplayedHeader] = "true";
                    return Results.Accepted($"/api/client/runs/{started.Run.Id}",
                        new { runId = started.Run.Id, workflowId = id, status = started.Run.Status, deduplicated = started.Replayed });
                }
                catch (ClientStartException ex) when (ex.Code == ClientProblemCodes.IdempotencyKeyReused)
                {
                    return Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: ex.Message,
                        detail: "Use a new key for another workflow or other parameters.", extensions: new Dictionary<string, object?> { ["code"] = ex.Code });
                }
                catch (ClientStartException ex) { return Invalid(ex.Errors.ToDictionary(e => e.Key, e => new[] { e.Value }), ex.Code); }
                catch (WorkflowException ex) { return Results.Problem(statusCode: ex.Conflict ? 409 : 400, title: ex.Message); }
            }
        });

        client.MapGet("/runs/{id:guid}", (HttpContext context, Guid id, ClientRuns runs) =>
            runs.Get(context.Client()!.Id, id) is { } run ? Results.Ok(run) : RunNotFound(id));

        client.MapGet("/runs/{id:guid}/events", async (HttpContext context, Guid id, ClientRuns runs, ClientStreams streams) =>
        {
            var who = context.Client()!.Id;
            if (runs.Get(who, id) is not { } run) return RunNotFound(id);
            using var lease = streams.TryOpen(who);
            if (lease is null)
                return Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many open streams",
                    detail: $"A token can hold {ClientStreams.MaxPerToken} open streams. Close one first.");
            using var stop = EventEndpoints.StreamLifetime(context, lease.Closed);
            EventEndpoints.StartStream(context);
            try { await FollowAsync(context.Response, run, () => runs.Get(who, id), stop.Token); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { } // The client left, its token was revoked or the node stops.
            return Results.Empty;
        });
        return api;
    }

    /// <summary>Sends the whole run at once and after each change, then <c>end</c>. Real time: a test's clock must not hold a client.</summary>
    private static async Task FollowAsync(HttpResponse response, ClientRun run, Func<ClientRun?> read, CancellationToken ct)
    {
        var sent = "";
        var quiet = System.Diagnostics.Stopwatch.StartNew();
        for (var now = run; now is not null; now = read())
        {
            var data = JsonSerializer.Serialize(now, LedgerJson.PublicOptions);
            if (data != sent)
            {
                await EventEndpoints.WriteAsync(response, $"event: status\ndata: {sent = data}\n\n", ct);
                quiet.Restart();
            }
            else if (quiet.Elapsed >= EventEndpoints.KeepAliveInterval)
            {
                await EventEndpoints.WriteAsync(response, ": keepalive\n\n", ct);
                quiet.Restart();
            }
            if (now.Finished) break;
            await Task.Delay(Look, ct);
        }
        await EventEndpoints.WriteAsync(response, "event: end\ndata: {}\n\n", ct);
    }

    private static (ClientStart? Start, Dictionary<string, string[]> Errors, string? Code) Read(JsonElement body, Guid workflow, string? key)
    {
        var errors = new Dictionary<string, string[]>();
        void Error(string field, string message) => errors[field] = [.. errors.GetValueOrDefault(field, []), message];
        string? code = null;
        if (body.ValueKind != JsonValueKind.Object) return (null, new() { [""] = ["The body must be a JSON object."] }, null);
        foreach (var p in body.EnumerateObject())
            if (p.Name is not ("parameters" or "callback" or "modelTier")) Error(p.Name, "Unknown property.");
        var parameters = new Dictionary<string, string>();
        if (body.TryGetProperty("parameters", out var given) && given.ValueKind != JsonValueKind.Null)
        {
            if (given.ValueKind != JsonValueKind.Object) Error("parameters", "Must be an object with a text for each parameter.");
            else
                foreach (var p in given.EnumerateObject())
                    if (p.Value.ValueKind != JsonValueKind.String) Error($"parameters.{p.Name}", "Must be text.");
                    else if (!parameters.TryAdd(p.Name, p.Value.GetString()!)) Error($"parameters.{p.Name}", "Give it once.");
        }
        string? modelTier = null;
        if (body.TryGetProperty("modelTier", out var tierEl) && tierEl.ValueKind != JsonValueKind.Null)
        {
            if (tierEl.ValueKind == JsonValueKind.String && Agents.ModelTiers.TryParse(tierEl.GetString(), out _))
                modelTier = tierEl.GetString();
            else Error("modelTier", $"Must be one of {string.Join(", ", Agents.ModelTiers.Slugs)}.");
        }
        var callback = JobDraftParser.ParseCallback(body, Error, ref code);
        if (errors.Count > 0) return (null, errors, code);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{workflow}\n{body.GetRawText()}")));
        return (new(parameters, hash, key, callback?.Url, callback?.Secret, modelTier), errors, null);
    }

    private static IResult Invalid(Dictionary<string, string[]> errors, string? code) =>
        Results.ValidationProblem(errors, title: "The run is not valid", extensions: code is null ? null : new Dictionary<string, object?> { ["code"] = code });

    private static IResult RunNotFound(Guid id) => NotFound("Run not found", $"This client started no run {id}.");

    private static IResult NotFound(string title, string detail) => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: title, detail: detail);
}
