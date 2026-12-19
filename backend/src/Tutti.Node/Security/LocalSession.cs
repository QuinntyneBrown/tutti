using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Tutti.Node.Security;

/// <summary>
/// Browser sessions for the local UI (L2-047). The session cookie is HttpOnly; the CSRF
/// cookie holds an HMAC of the session ID under a key that lives only in this process, and
/// the UI echoes it in <c>X-CSRF-Token</c>. A restart issues new cookies on the next page load
/// or <c>GET /api/session</c>.
/// </summary>
public sealed class LocalSession
{
    public const string SessionCookie = "__Host-Tutti";
    public const string CsrfCookie = "__Host-Tutti-CSRF";
    public const string CsrfHeader = "X-CSRF-Token";

    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    /// <summary>Keeps a valid session, or starts a new one, and (re)sets both cookies.</summary>
    public void Issue(HttpContext context)
    {
        var sessionId = context.Request.Cookies[SessionCookie];
        if (string.IsNullOrEmpty(sessionId) || sessionId.Length != 43)
            sessionId = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        var common = new CookieOptions { Secure = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true };
        context.Response.Cookies.Append(SessionCookie, sessionId, new CookieOptions(common) { HttpOnly = true });
        context.Response.Cookies.Append(CsrfCookie, TokenFor(sessionId), new CookieOptions(common) { HttpOnly = false });
    }

    /// <summary>True when the request carries a session cookie and that session's CSRF token in the header.</summary>
    public bool HasValidCsrfToken(HttpRequest request)
    {
        var sessionId = request.Cookies[SessionCookie];
        var header = request.Headers[CsrfHeader].ToString();
        if (string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(header)) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(TokenFor(sessionId)), Encoding.ASCII.GetBytes(header));
    }

    public bool HasSession(HttpRequest request) => !string.IsNullOrEmpty(request.Cookies[SessionCookie]);

    /// <summary>
    /// True when the request carries a session issued by this process: the CSRF cookie must be the
    /// HMAC of the session cookie. Used where a request cannot send headers, such as EventSource.
    /// </summary>
    public bool HasValidSession(HttpRequest request)
    {
        var sessionId = request.Cookies[SessionCookie];
        var csrf = request.Cookies[CsrfCookie];
        if (string.IsNullOrEmpty(sessionId) || sessionId.Length != 43 || string.IsNullOrEmpty(csrf)) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(TokenFor(sessionId)), Encoding.ASCII.GetBytes(csrf));
    }

    private string TokenFor(string sessionId) =>
        WebEncoders.Base64UrlEncode(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(sessionId)));
}
