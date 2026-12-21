using Tutti.Node.Clients;
using Tutti.Node.Hosting;

namespace Tutti.Node.Security;

/// <summary>
/// Web app origins (L2-078): what a browser page on another origin may do with a client token. Only client routes
/// (<see cref="ClientRoutes"/>) ever answer with CORS headers, never <c>Access-Control-Allow-Credentials</c>, and the
/// UI session's own-origin rule (L2-047) does not change. An origin is compared as <see cref="ClientTokenStore.NormalizeOrigin"/>
/// writes it; nothing is cached, so a change in Settings applies to the next request.
/// </summary>
public static class WebOrigins
{
    public const string AllowMethods = "GET, POST";
    public const string AllowHeaders = "Authorization, Content-Type, Idempotency-Key, Last-Event-ID";
    public const string ExposeHeaders = "Location, Idempotency-Replayed, Retry-After";
    public const string MaxAge = "600";
    public const string NotAllowed = "This web app's address is not allowed for this token. Add it in Tutti's Settings.";

    /// <summary>A browser's CORS preflight: <c>OPTIONS</c> with <c>Origin</c> and <c>Access-Control-Request-Method</c>.</summary>
    public static bool IsPreflight(HttpRequest request) =>
        HttpMethods.IsOptions(request.Method) && request.Headers.Origin.Count > 0 && request.Headers.AccessControlRequestMethod.Count > 0;

    /// <summary>The request's <c>Origin</c> when it is another site's, not the node's own: null otherwise.</summary>
    public static string? ForeignOrigin(HttpRequest request, WebHostOptions web)
    {
        var origin = request.Headers.Origin.ToString();
        if (origin.Length == 0) return null;
        var own = $"http://localhost:{web.Port}";
        var normalized = ClientTokenStore.NormalizeOrigin(origin);
        if (normalized is not null && (normalized == own || normalized == $"http://127.0.0.1:{web.Port}" || normalized == $"http://[::1]:{web.Port}")) return null;
        return origin;
    }

    // Before sign-in there is no authenticated client. This grant covers only preflight and generic errors.
    internal static bool Eligible(ClientTokenStore tokens, string origin, string method, PathString path) =>
        ClientRoutes.Allows(method, path) && ClientTokenStore.NormalizeOrigin(origin) is { } normalized
        && tokens.AnyActiveAllows(normalized);

    internal static void AllowAuthenticationError(HttpContext context, ClientTokenStore tokens, WebHostOptions web)
    {
        var request = context.Request;
        if (request.Headers.Authorization.Count != 1 ||
            !request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
            ForeignOrigin(request, web) is not { } origin || !Eligible(tokens, origin, request.Method, request.Path)) return;

        Allow(context.Response, origin);
        context.Response.Headers.AccessControlExposeHeaders = "Retry-After";
    }

    internal static void Allow(HttpResponse response, string origin)
    {
        response.Headers.AccessControlAllowOrigin = origin;
        response.Headers.Append("Vary", "Origin");
    }
}

/// <summary>
/// Answers a CORS preflight for an <c>/api</c> route from another origin (L2-078), before any sign-in, since a preflight
/// carries no token: <c>204</c> with the CORS headers when the route is a client route and an active token lists the
/// origin, <c>403</c> without them otherwise.
/// </summary>
public sealed class WebOriginPreflight(RequestDelegate next, ClientTokenStore tokens, WebHostOptions web)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!request.Path.StartsWithSegments("/api") || !WebOrigins.IsPreflight(request) || WebOrigins.ForeignOrigin(request, web) is not { } origin)
        {
            await next(context);
            return;
        }

        var method = request.Headers.AccessControlRequestMethod.ToString();
        if (!WebOrigins.Eligible(tokens, origin, method, request.Path))
        {
            await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "This web app's address is not allowed",
                detail: WebOrigins.NotAllowed).ExecuteAsync(context);
            return;
        }

        var headers = context.Response.Headers;
        WebOrigins.Allow(context.Response, origin);
        headers.AccessControlAllowMethods = WebOrigins.AllowMethods;
        headers.AccessControlAllowHeaders = WebOrigins.AllowHeaders;
        headers.AccessControlMaxAge = WebOrigins.MaxAge;
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }
}

/// <summary>
/// After a client signs in (L2-060): a request from another origin passes only if that origin is in its own token's list,
/// and its answer carries <c>Access-Control-Allow-Origin</c>, <c>Vary: Origin</c> and the exposed headers. Otherwise
/// <c>403</c>, with no CORS headers (L2-078 AC2, AC3).
/// </summary>
public sealed class WebOriginCheck(RequestDelegate next, WebHostOptions web)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var client = context.Client();
        if (client is null || WebOrigins.ForeignOrigin(context.Request, web) is not { } origin)
        {
            await next(context);
            return;
        }

        var normalized = ClientTokenStore.NormalizeOrigin(origin);
        if (normalized is null || !client.AllowedOrigins.Contains(normalized, StringComparer.Ordinal))
        {
            await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "This web app's address is not allowed",
                detail: WebOrigins.NotAllowed).ExecuteAsync(context);
            return;
        }

        WebOrigins.Allow(context.Response, origin);
        context.Response.Headers.AccessControlExposeHeaders = WebOrigins.ExposeHeaders;
        await next(context);
    }
}
