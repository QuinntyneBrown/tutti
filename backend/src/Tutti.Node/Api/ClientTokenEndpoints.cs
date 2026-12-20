using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Security;

namespace Tutti.Node.Api;

/// <summary>The owner's client token routes (L2-059): list and create. They are owner routes (<see cref="OwnerRoutes"/>).</summary>
public static class ClientTokenEndpoints
{
    public static RouteGroupBuilder MapClientTokenEndpoints(this RouteGroupBuilder api)
    {
        var tokens = api.MapGroup("/client-tokens").RequireOwner();

        tokens.MapGet("", (ClientTokenStore store) => Results.Ok(store.List().Select(Body)));

        tokens.MapPost("", async (HttpContext context, ClientTokenStore store) =>
        {
            var (document, error) = await JsonBody.ReadAsync(context, 4 * 1024);
            if (error is not null) return error;
            using (document)
            {
                var root = document!.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    return Results.ValidationProblem(new Dictionary<string, string[]> { [""] = ["The body must be a JSON object."] },
                        title: "The client is not valid");
                var errors = new Dictionary<string, string[]>();
                foreach (var p in root.EnumerateObject())
                    if (p.Name != "name") errors[p.Name] = ["Unknown property."];
                var raw = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                var name = ClientTokenStore.NormalizeName(raw);
                if (name is null)
                    errors["name"] = [string.IsNullOrWhiteSpace(raw) ? "Give the client a name." : $"Use at most {ClientTokenStore.MaxName} characters."];
                if (errors.Count > 0) return Results.ValidationProblem(errors, title: "The client is not valid");

                var created = store.Create(name!);
                return created.Refusal switch
                {
                    ClientTokenRefusal.NameTaken => Results.ValidationProblem(
                        new Dictionary<string, string[]> { ["name"] = ["A client with this name already exists"] },
                        statusCode: StatusCodes.Status409Conflict, title: "A client with this name already exists"),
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
            }
        });

        return api;
    }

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
