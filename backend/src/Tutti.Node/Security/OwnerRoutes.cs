namespace Tutti.Node.Security;

/// <summary>
/// Owner routes (L2-059): only the owner, in the Tutti app on this computer, may call them. A request with an
/// <c>Authorization</c> header is a client request (L2-060), so it gets <c>403</c> even when it also carries the
/// session cookie; a request without a valid UI session gets <c>401</c>. Mutating requests also need the CSRF token,
/// which <see cref="LocalApiProtection"/> checks.
/// </summary>
public static class OwnerRoutes
{
    public static RouteGroupBuilder RequireOwner(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            var request = context.HttpContext.Request;
            if (request.Headers.Authorization.Count > 0)
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Only the owner can do this",
                    detail: "Client tokens can't use this part of Tutti. Use the Tutti app on this computer.");
            var session = context.HttpContext.RequestServices.GetRequiredService<LocalSession>();
            if (!session.HasValidSession(request))
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "No session",
                    detail: "Reload the page to start a new session.");
            return await next(context);
        });
        return group;
    }
}
