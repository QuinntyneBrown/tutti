using System.Text.Json;
using Microsoft.Extensions.Primitives;
using Tutti.Node.Clients;
using Tutti.Node.Seams;

namespace Tutti.Node.Security;

/// <summary>What a browser is to this node (L2-304): the owner's own on this computer, a paired tablet, or a device that isn't paired.</summary>
public enum DeviceKind { Owner, Paired, New }

/// <summary>
/// Requests from the home network (L2-076). The node listens only on loopback (L2-042); the gateway's listener on
/// port 7443 passes on what devices on the home network send, marked <c>Tutti-Network: home</c> with the device's
/// address in <c>X-Forwarded-For</c>, and replaces any mark a request brought. There are three kinds:
/// <list type="bullet">
/// <item>With a client token, it never has a UI session: its cookies are dropped and none is set.
/// <see cref="ClientAuthentication"/> lets it reach the client routes only, and the app answers <c>403</c>.</item>
/// <item>With the cookie of a paired tablet (L2-304), it has its session, for <see cref="TabletRoutes"/> only. It ends
/// when the tablet is removed.</item>
/// <item>Any other request loses its cookies and gets the page for the pairing code, its files and
/// <c>POST /api/pairing</c>. The rest of <c>/api</c> answers <c>401</c>.</item>
/// </list>
/// </summary>
public sealed class HomeNetworkGuard(RequestDelegate next, PairedTablets tablets, IRealtimeNotifier notifier)
{
    public const string Header = "Tutti-Network";
    public const string Home = "home";
    /// <summary>Says which paired tablet this is.</summary>
    public const string DeviceCookie = "__Host-Tutti-Device";
    private const string Key = "tutti.home-network";
    private const string Pairing = "/api/pairing";

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!string.Equals(request.Headers[Header], Home, StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        context.Items[Key] = DeviceKind.New;
        var client = request.Headers.Authorization.Count > 0 || request.Query.ContainsKey(ClientAuthentication.AddressParameter) || WebOrigins.IsPreflight(request);
        if (!client && tablets.Recognize(request.Cookies[DeviceCookie], out var id, out var ended))
        {
            context.Items[Key] = DeviceKind.Paired;
            await PassTabletAsync(context, id, ended);
            return;
        }

        request.Headers.Cookie = StringValues.Empty;
        var api = request.Path.StartsWithSegments("/api");
        if (!client && (IsPairing(context) || !api && IsRead(request)))
        {
            await next(context);
            return;
        }

        context.Response.OnStarting(() =>
        {
            context.Response.Headers.Remove("Set-Cookie");
            return Task.CompletedTask;
        });

        if (!api)
        {
            await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "The Tutti app opens only on this computer",
                detail: "Other devices on the home network can send jobs with a client token, or be paired as a tablet.").ExecuteAsync(context);
            return;
        }

        // A browser's CORS preflight never carries a token: WebOriginPreflight answers it (L2-078).
        if (!client)
        {
            context.Response.Headers.WWWAuthenticate = ClientAuthentication.Challenge;
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Send a client token",
                detail: "Devices on the home network need a client token: Authorization: Bearer <token>.").ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    /// <summary>Lets a paired tablet read the app and call the routes of tablet mode, for as long as it is paired.</summary>
    private async Task PassTabletAsync(HttpContext context, Guid id, CancellationToken ended)
    {
        var request = context.Request;
        var allowed = request.Path.StartsWithSegments("/api")
            ? TabletRoutes.Allows(request.Method, request.Path) && (!HttpMethods.IsPut(request.Method) || request.Path != TabletRoutes.Settings || await ChangesOnlyAcceptingAsync(request))
            : IsRead(request);
        if (!allowed)
        {
            await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "A paired tablet can't do this",
                detail: "Do this in the Tutti app on the computer.").ExecuteAsync(context);
            return;
        }

        if (tablets.Touch(id)) notifier.Publish([Api.TabletEndpoints.Scope]);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, ended);
        context.RequestAborted = lifetime.Token;
        await next(context);
    }

    /// <summary>Whether a change to this computer's settings is only about taking jobs. The body can be read again after it.</summary>
    private static async Task<bool> ChangesOnlyAcceptingAsync(HttpRequest request)
    {
        const int limit = 1024;
        if (request.ContentLength > limit) return false;
        request.EnableBuffering(limit, limit);
        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: request.HttpContext.RequestAborted);
            request.Body.Position = 0;
            return document.RootElement is { ValueKind: JsonValueKind.Object } root && root.EnumerateObject().Any() && root.EnumerateObject().All(p => p.Name == "accepting");
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return false; // Not JSON, or more than the limit.
        }
    }

    private static bool IsRead(HttpRequest request) => HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);

    /// <summary>True for a device that sends a pairing code. It has no session yet, so it has no CSRF token either.</summary>
    public static bool IsPairing(HttpContext context) =>
        HttpMethods.IsPost(context.Request.Method) && context.Request.Path == Pairing && DeviceOf(context) == DeviceKind.New;

    /// <summary>What sent the request: <see cref="DeviceKind.Owner"/> unless the gateway passed it on from the home network.</summary>
    public static DeviceKind DeviceOf(HttpContext context) => context.Items.TryGetValue(Key, out var kind) ? (DeviceKind)kind! : DeviceKind.Owner;

    /// <summary>
    /// Sets the cookie of a paired tablet for the longest time a browser allows. It is Lax, so the page also opens
    /// paired from the home screen or a link; what changes something still needs the Strict session and its CSRF token.
    /// </summary>
    public static void SetDeviceCookie(HttpResponse response, string secret) =>
        response.Cookies.Append(DeviceCookie, secret, new CookieOptions
        {
            Secure = true, HttpOnly = true, SameSite = SameSiteMode.Lax, Path = "/", IsEssential = true, MaxAge = TimeSpan.FromDays(400),
        });

    /// <summary>True when the gateway passed this request on from a device on the home network.</summary>
    public static bool IsFromHomeNetwork(HttpContext context) => context.Items.ContainsKey(Key);

    /// <summary>Who sent the request: the device's address, as the gateway gives it, for the home network; this computer otherwise.</summary>
    public static string ClientAddress(HttpContext context) =>
        IsFromHomeNetwork(context) && context.Request.Headers["X-Forwarded-For"].ToString().Split(',')[0].Trim() is { Length: > 0 } device
            ? device
            : context.Connection.RemoteIpAddress?.ToString() ?? "local";
}
