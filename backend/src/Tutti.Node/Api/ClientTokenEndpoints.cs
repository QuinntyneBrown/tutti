using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Jobs;
using Tutti.Node.Seams;
using Tutti.Node.Security;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

/// <summary>
/// The owner's client token routes: list and create (L2-059), rename and revoke (L2-061). They are owner routes
/// (<see cref="OwnerRoutes"/>), and each change publishes the <c>client-tokens</c> scope.
/// </summary>
public static class ClientTokenEndpoints
{
    public static RouteGroupBuilder MapClientTokenEndpoints(this RouteGroupBuilder api)
    {
        var tokens = api.MapGroup("/client-tokens").RequireOwner();

        tokens.MapGet("", (ClientTokenStore store) => Results.Ok(store.List().Select(Body)));

        tokens.MapPost("", async (HttpContext context, ClientTokenStore store, WorkflowTemplates templates, JobTemplates jobTemplates, IRealtimeNotifier notifier) =>
        {
            var (name, origins, workflows, chosenJobs, error) = await ReadBodyAsync(context, templates, jobTemplates, nameRequired: true);
            if (error is not null) return error;

            var created = store.Create(name!, origins, workflows, chosenJobs);
            if (created.Refusal is null) notifier.Publish([Scope]);
            return created.Refusal switch
            {
                ClientTokenRefusal.NameTaken => NameTaken(),
                ClientTokenRefusal.Limit => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Too many client tokens",
                    detail: $"This computer already has {ClientTokenStore.MaxActive} client tokens. Revoke one first.",
                    extensions: new Dictionary<string, object?> { ["code"] = "client-token-limit" }),
                _ => Results.Created($"/api/client-tokens/{created.Token!.Id}", new
                {
                    id = created.Token.Id,
                    name = created.Token.Name,
                    prefix = created.Token.Prefix,
                    token = created.Secret, // shown once: the node keeps only its hash
                    createdAt = created.Token.CreatedAt,
                }),
            };
        });

        // L2-061: rename; L2-078: the web app origins. The token keeps working under its new name.
        tokens.MapPatch("/{id}", async (string id, HttpContext context, ClientTokenStore store, WorkflowTemplates templates, JobTemplates jobTemplates, IRealtimeNotifier notifier) =>
        {
            if (!Guid.TryParse(id, out var tokenId) || store.Get(tokenId) is null) return NotFound();
            var (name, origins, workflows, chosenJobs, error) = await ReadBodyAsync(context, templates, jobTemplates, nameRequired: false);
            if (error is not null) return error;

            var renamed = store.Update(tokenId, name, origins, workflows, chosenJobs);
            if (renamed.Refusal is null) notifier.Publish([Scope]);
            return renamed.Refusal switch
            {
                ClientTokenRefusal.NotFound => NotFound(),
                ClientTokenRefusal.NameTaken => NameTaken(),
                ClientTokenRefusal.Revoked => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "This token was revoked",
                    detail: "This token was revoked. It can't be changed."),
                _ => Results.Ok(Body(renamed.Token!)),
            };
        });

        // L2-061: revoke. The next request with the token is refused; jobs it already sent keep running.
        tokens.MapDelete("/{id}", (string id, ClientTokenStore store, IRealtimeNotifier notifier, Clients.ClientStreams streams) =>
        {
            if (!Guid.TryParse(id, out var tokenId) || store.Revoke(tokenId) is not { } revoked) return NotFound();
            streams.CloseAll(tokenId); // L2-070 AC7
            notifier.Publish([Scope]);
            return Results.Ok(Body(revoked));
        });

        return api;
    }

    /// <summary>The realtime scope that tells open Settings pages to reload the list.</summary>
    public const string Scope = "client-tokens";

    /// <summary>What an origin must look like (L2-078 AC5), as the drawer says it.</summary>
    public const string OriginRule = "Enter an origin like https://kitchen.local:5173 — scheme and host, no path.";

    /// <summary>
    /// Reads <c>{ "name": …, "allowedOrigins": [ … ], "workflows": [ … ] }</c>, the only properties a client token's body may have, and checks
    /// their rules: the name always on create, and at least one of them on a change. Origins come back normalized, once each.
    /// </summary>
    private static async Task<(string? Name, IReadOnlyList<string>? Origins, IReadOnlyList<Guid>? Workflows, IReadOnlyList<Guid>? JobTemplates, IResult? Error)> ReadBodyAsync(
        HttpContext context, WorkflowTemplates templates, JobTemplates jobTemplateStore, bool nameRequired)
    {
        var (document, error) = await JsonBody.ReadAsync(context, 8 * 1024);
        if (error is not null) return (null, null, null, null, error);
        using (document)
        {
            var root = document!.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return (null, null, null, null, Results.ValidationProblem(new Dictionary<string, string[]> { [""] = ["The body must be a JSON object."] },
                    title: "The client is not valid"));
            var errors = new Dictionary<string, string[]>();
            foreach (var p in root.EnumerateObject())
                if (p.Name is not ("name" or "allowedOrigins" or "workflows" or "jobTemplates")) errors[p.Name] = ["Unknown property."];

            string? name = null;
            var hasName = root.TryGetProperty("name", out var n);
            if (hasName || nameRequired)
            {
                var raw = hasName && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                name = ClientTokenStore.NormalizeName(raw);
                if (name is null)
                    errors["name"] = [string.IsNullOrWhiteSpace(raw) ? "Give the client a name." : $"Use at most {ClientTokenStore.MaxName} characters."];
            }

            List<string>? origins = null;
            if (root.TryGetProperty("allowedOrigins", out var list))
            {
                if (list.ValueKind != JsonValueKind.Array)
                    errors["allowedOrigins"] = ["Send the origins as a list."];
                else if (list.GetArrayLength() > ClientTokenStore.MaxOrigins)
                    errors["allowedOrigins"] = [$"Use at most {ClientTokenStore.MaxOrigins} origins."];
                else
                {
                    origins = [];
                    var i = 0;
                    foreach (var item in list.EnumerateArray())
                    {
                        var origin = item.ValueKind == JsonValueKind.String ? ClientTokenStore.NormalizeOrigin(item.GetString()) : null;
                        if (origin is null) errors[$"allowedOrigins[{i}]"] = [OriginRule];
                        else if (!origins.Contains(origin)) origins.Add(origin);
                        i++;
                    }
                }
            }

            // L2-285 AC1: only workflows saved on this computer can be chosen.
            List<Guid>? workflows = null;
            if (root.TryGetProperty("workflows", out var chosen))
            {
                var saved = templates.List().Select(t => t.Id).ToHashSet();
                if (chosen.ValueKind != JsonValueKind.Array || chosen.EnumerateArray().Any(i => i.ValueKind != JsonValueKind.String || !i.TryGetGuid(out var id) || !saved.Contains(id)))
                    errors["workflows"] = ["Choose from the saved workflows."];
                else workflows = [.. chosen.EnumerateArray().Select(i => i.GetGuid()).Distinct()];
            }

            List<Guid>? chosenJobTemplates = null;
            if (root.TryGetProperty("jobTemplates", out var chosenJobs))
            {
                var savedJobs = jobTemplateStore.List().Select(t => t.Id).ToHashSet();
                if (chosenJobs.ValueKind != JsonValueKind.Array || chosenJobs.EnumerateArray().Any(i => i.ValueKind != JsonValueKind.String || !i.TryGetGuid(out var id) || !savedJobs.Contains(id)))
                    errors["jobTemplates"] = ["Choose from the saved job templates."];
                else chosenJobTemplates = [.. chosenJobs.EnumerateArray().Select(i => i.GetGuid()).Distinct()];
            }

            if (!nameRequired && !hasName && origins is null && workflows is null && chosenJobTemplates is null && errors.Count == 0)
                errors[""] = ["Send a name, allowed origins, workflows or job templates."];
            return errors.Count > 0 ? (null, null, null, null, Results.ValidationProblem(errors, title: "The client is not valid")) : (name, origins, workflows, chosenJobTemplates, null);
        }
    }

    private static IResult NameTaken() => Results.ValidationProblem(
        new Dictionary<string, string[]> { ["name"] = ["A client with this name already exists"] },
        statusCode: StatusCodes.Status409Conflict, title: "A client with this name already exists");

    private static IResult NotFound() => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "No such client",
        detail: "This client token doesn't exist on this computer.");

    /// <summary>What the owner sees of a token: never the token or its hash.</summary>
    public static object Body(ClientToken t) => new
    {
        id = t.Id,
        name = t.Name,
        prefix = t.Prefix,
        createdAt = t.CreatedAt,
        lastUsedAt = t.LastUsedAt,
        revokedAt = t.RevokedAt,
        allowedOrigins = t.AllowedOrigins,
        workflows = t.Workflows,
        jobTemplates = t.AllowedJobTemplates,
    };
}
