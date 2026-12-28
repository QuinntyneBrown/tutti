using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

/// <summary>Client routes for listing and starting saved job templates (L2-317).</summary>
public static class ClientJobTemplateEndpoints
{
    public static RouteGroupBuilder MapClientJobTemplateEndpoints(this RouteGroupBuilder api)
    {
        var client = api.MapGroup("/client");
        client.AddEndpointFilter(async (context, next) => context.HttpContext.Client() is null
            ? Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign in with a client token", detail: "Send the token as Authorization: Bearer <token>.")
            : await next(context));

        client.MapGet("/job-templates", (HttpContext context, ClientJobTemplates templates) =>
            Results.Ok(templates.Allowed(context.Client()!)));

        client.MapPost("/job-templates/{id:guid}/jobs", async (HttpContext context, Guid id, ClientJobTemplates templates, NodeHealth health) =>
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
                    if (templates.Start(context.Client()!, id, start) is not { } started)
                        return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Job template not found", detail: $"This token can start no job template {id}.");
                    if (started.Replayed) context.Response.Headers[IdempotencyKeys.ReplayedHeader] = "true";
                    return Results.Accepted($"/api/jobs/{started.JobId}", new
                    {
                        jobId = started.JobId,
                        templateId = id,
                        status = started.Status.ToString(),
                        deduplicated = started.Replayed,
                    });
                }
                catch (ClientStartException ex) when (ex.Code == ClientProblemCodes.IdempotencyKeyReused)
                {
                    return Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: ex.Message,
                        detail: "Use a new key for another job template or other parameters.", extensions: new Dictionary<string, object?> { ["code"] = ex.Code });
                }
                catch (ClientStartException ex) { return Invalid(ex.Errors.ToDictionary(e => e.Key, e => new[] { e.Value }), ex.Code); }
                catch (WorkflowException ex) { return Results.Problem(statusCode: ex.Conflict ? 409 : 400, title: ex.Message); }
            }
        });
        return api;
    }

    private static (ClientJobStart? Start, Dictionary<string, string[]> Errors, string? Code) Read(JsonElement body, Guid templateId, string? key)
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
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{templateId}\n{body.GetRawText()}")));
        return (new(parameters, hash, key, callback, modelTier), errors, null);
    }

    private static IResult Invalid(Dictionary<string, string[]> errors, string? code) =>
        Results.ValidationProblem(errors, title: "The job request is not valid", extensions: code is null ? null : new Dictionary<string, object?> { ["code"] = code });
}
