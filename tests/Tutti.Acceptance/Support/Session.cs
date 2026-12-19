namespace Tutti.Acceptance.Support;

public static class Session
{
    /// <summary>Name and value of each cookie a response sets.</summary>
    public static Dictionary<string, string> CookiesFrom(HttpResponseMessage response) =>
        SetCookieHeaders(response)
            .Select(h => h.Split(';')[0].Split('=', 2))
            .ToDictionary(p => p[0], p => p[1]);

    public static IEnumerable<string> SetCookieHeaders(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];
}
