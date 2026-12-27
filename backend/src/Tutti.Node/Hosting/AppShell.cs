using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.FileProviders;
using Tutti.Node.Security;

namespace Tutti.Node.Hosting;

/// <summary>
/// Serves the Angular app shell (index.html) for "/" and client-side routes: starts the
/// browser session (L2-047) and gives Angular a per-response style nonce through
/// <c>ngCspNonce</c>, matched by the response's Content-Security-Policy. It also says in the page what the device is
/// (L2-304). One that isn't paired gets no session, and a paired tablet gets its cookie again, so it lasts.
/// </summary>
public sealed class AppShell(IFileProvider files, LocalSession session)
{
    public const string NoncePlaceholder = "__TUTTI_CSP_NONCE__";
    public const string DevicePlaceholder = "__TUTTI_DEVICE__";

    public async Task ServeAsync(HttpContext context)
    {
        var file = files.GetFileInfo("index.html");
        if (!file.Exists)
        {
            await Results.NotFound().ExecuteAsync(context);
            return;
        }

        string html;
        await using (var stream = file.CreateReadStream())
        using (var reader = new StreamReader(stream))
            html = await reader.ReadToEndAsync(context.RequestAborted);

        var nonce = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
        var device = HomeNetworkGuard.DeviceOf(context);
        if (device != DeviceKind.New) session.Issue(context);
        if (device == DeviceKind.Paired) HomeNetworkGuard.SetDeviceCookie(context.Response, context.Request.Cookies[HomeNetworkGuard.DeviceCookie]!);
        context.Response.Headers.ContentSecurityPolicy = $"{LocalApiProtection.BaseCsp}; style-src 'self' 'nonce-{nonce}'";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(html.Replace(NoncePlaceholder, nonce).Replace(DevicePlaceholder, device.ToString().ToLowerInvariant()), context.RequestAborted);
    }
}

/// <summary>Hides index.html from the static file middleware so it is always served through <see cref="AppShell"/>.</summary>
public sealed class ShellHidingFileProvider(IFileProvider inner) : IFileProvider
{
    public IFileInfo GetFileInfo(string subpath) =>
        subpath.TrimStart('/').Equals("index.html", StringComparison.OrdinalIgnoreCase) ? new NotFoundFileInfo(subpath) : inner.GetFileInfo(subpath);

    public IDirectoryContents GetDirectoryContents(string subpath) => inner.GetDirectoryContents(subpath);

    public Microsoft.Extensions.Primitives.IChangeToken Watch(string filter) => inner.Watch(filter);
}
