using Microsoft.Extensions.Primitives;

namespace Tutti.Node.Security;

/// <summary>
/// Requests from the home network (L2-076). The node listens only on loopback (L2-042); the gateway's listener on
/// port 7443 passes on what devices on the home network send, marked <c>Tutti-Network: home</c> with the device's
/// address in <c>X-Forwarded-For</c>, and replaces any mark a request brought. Such a request never has a UI
/// session: its cookies are dropped and none is set. Without a token it gets <c>401</c>; outside <c>/api</c>, the
/// app, it gets <c>403</c>. With a token, <see cref="ClientAuthentication"/> lets it reach the client routes only.
/// </summary>
public sealed class HomeNetworkGuard(RequestDelegate next)
{
    public const string Header = "Tutti-Network";
    public const string Home = "home";
    private const string Key = "tutti.home-network";

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!string.Equals(request.Headers[Header], Home, StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        context.Items[Key] = true;
        request.Headers.Cookie = StringValues.Empty;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.Remove("Set-Cookie");
            return Task.CompletedTask;
        });

        if (!request.Path.StartsWithSegments("/api"))
        {
            await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "The Tutti app opens only on this computer",
                detail: "Other devices on the home network can only send jobs, with a client token.").ExecuteAsync(context);
            return;
        }

        // A browser's CORS preflight never carries a token: WebOriginPreflight answers it (L2-078).
        if (request.Headers.Authorization.Count == 0 && !request.Query.ContainsKey(ClientAuthentication.AddressParameter) && !WebOrigins.IsPreflight(request))
        {
            context.Response.Headers.WWWAuthenticate = ClientAuthentication.Challenge;
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Send a client token",
                detail: "Devices on the home network need a client token: Authorization: Bearer <token>.").ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    /// <summary>True when the gateway passed this request on from a device on the home network.</summary>
    public static bool IsFromHomeNetwork(HttpContext context) => context.Items.ContainsKey(Key);

    /// <summary>Who sent the request: the device's address, as the gateway gives it, for the home network; this computer otherwise.</summary>
    public static string ClientAddress(HttpContext context) =>
        IsFromHomeNetwork(context) && context.Request.Headers["X-Forwarded-For"].ToString().Split(',')[0].Trim() is { Length: > 0 } device
            ? device
            : context.Connection.RemoteIpAddress?.ToString() ?? "local";
}
