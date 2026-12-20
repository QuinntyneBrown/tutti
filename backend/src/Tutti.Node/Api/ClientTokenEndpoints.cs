using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Seams;
using Tutti.Node.Security;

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

        tokens.MapPost("", async (HttpContext context, ClientTokenStore store, IRealtimeNotifier notifier) =>
        {
            var (name, error) = await ReadNameAsync(context);
            if (error is not null) return error;

            var created = store.Create(name!);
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

        // L2-061: rename. The token keeps working under its new name.
        tokens.MapPatch("/{id}", async (string id, HttpContext context, ClientTokenStore store, IRealtimeNotifier notifier) =>
        {
            if (!Guid.TryParse(id, out var tokenId) || store.Get(tokenId) is null) return NotFound();
            var (name, error) = await ReadNameAsync(context);
            if (error is not null) return error;

            var renamed = store.Rename(tokenId, name!);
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

    /// <summary>Reads <c>{ "name": … }</c>, the only property a client token's body may have, and checks the name rules.</summary>
    private static async Task<(string? Name, IResult? Error)> ReadNameAsync(HttpContext context)
    {
        var (document, error) = await JsonBody.ReadAsync(context, 4 * 1024);
        if (error is not null) return (null, error);
        using (document)
        {
            var root = document!.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return (null, Results.ValidationProblem(new Dictionary<string, string[]> { [""] = ["The body must be a JSON object."] },
                    title: "The client is not valid"));
            var errors = new Dictionary<string, string[]>();
            foreach (var p in root.EnumerateObject())
                if (p.Name != "name") errors[p.Name] = ["Unknown property."];
            var raw = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            var name = ClientTokenStore.NormalizeName(raw);
            if (name is null)
                errors["name"] = [string.IsNullOrWhiteSpace(raw) ? "Give the client a name." : $"Use at most {ClientTokenStore.MaxName} characters."];
            return errors.Count > 0 ? (null, Results.ValidationProblem(errors, title: "The client is not valid")) : (name, null);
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
    };
}
