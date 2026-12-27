using Tutti.Node.Hosting;

namespace Tutti.Node.Security;

/// <summary>
/// Guards the local API (L2-047): only loopback Host headers on the configured port
/// (DNS-rebinding protection), only the node's own Origin and a valid CSRF token on mutating
/// /api requests that carry no client token (a device that sends a pairing code has none yet, L2-304), and security headers on every response.
/// </summary>
public sealed class LocalApiProtection(RequestDelegate next, WebHostOptions web, LocalSession session, ILogger<LocalApiProtection> logger)
{
    public const string BaseCsp = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers.ContentSecurityPolicy = BaseCsp;

        if (!IsOwnAuthority(request.Host.Host, request.Host.Port))
        {
            logger.LogWarning("Refused request with Host {Host}", request.Host.Value);
            await Refuse(context, StatusCodes.Status421MisdirectedRequest, "Unknown host", "This node only answers on localhost.");
            return;
        }

        // A client request (L2-060) carries its token in the Authorization header, which a browser never sends by itself,
        // so it needs no Origin or CSRF check; ClientAuthentication checks the token next.
        if (request.Path.StartsWithSegments("/api") && IsMutating(request.Method) && request.Headers.Authorization.Count == 0)
        {
            var origin = request.Headers.Origin.ToString();
            if (origin.Length > 0 && !IsOwnOrigin(origin))
            {
                logger.LogWarning("Refused {Method} {Path} from origin {Origin}", request.Method, request.Path, origin);
                await Refuse(context, StatusCodes.Status403Forbidden, "Foreign origin", "Requests from other sites are not allowed.");
                return;
            }
            if (!HomeNetworkGuard.IsPairing(context) && !session.HasValidCsrfToken(request))
            {
                await Refuse(context, StatusCodes.Status403Forbidden, "Missing or invalid CSRF token", $"Reload the page and try again.");
                return;
            }
        }

        await next(context);
    }

    private bool IsOwnAuthority(string host, int? port) =>
        (port ?? 80) == web.Port && host.ToLowerInvariant() is "localhost" or "127.0.0.1" or "[::1]";

    private bool IsOwnOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttp
        && IsOwnAuthority(uri.HostNameType == UriHostNameType.IPv6 ? $"[{uri.IdnHost.Trim('[', ']')}]" : uri.Host, uri.Port);

    private static bool IsMutating(string method) =>
        HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

    private static Task Refuse(HttpContext context, int status, string title, string detail) =>
        Results.Problem(statusCode: status, title: title, detail: detail).ExecuteAsync(context);
}
