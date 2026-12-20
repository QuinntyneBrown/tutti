using Tutti.Node.Clients;
using Tutti.Node.Security;

namespace Tutti.Node.Api;

/// <summary>The client routes that are not about jobs (L2-060): who am I.</summary>
public static class ClientEndpoints
{
    public static RouteGroupBuilder MapClientEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/client", (HttpContext context) =>
        {
            if (context.Client() is not { } client)
            {
                context.Response.Headers.WWWAuthenticate = ClientAuthentication.Challenge;
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign in with a client token",
                    detail: "Send the token as Authorization: Bearer <token>.");
            }
            return Results.Ok(new { id = client.Id, name = client.Name });
        });
        return api;
    }
}
