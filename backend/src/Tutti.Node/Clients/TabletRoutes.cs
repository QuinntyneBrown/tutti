using System.Globalization;

namespace Tutti.Node.Clients;

/// <summary>
/// The routes a paired tablet reaches (L2-304): what tablet mode calls, and no other. Every other <c>/api</c> route
/// answers <c>403</c>. <c>{id}</c> is a GUID and <c>{card}</c> a whole number, so <c>/api/workflows/email</c> is not
/// <c>/api/workflows/{id}</c>. <c>frontend/e2e/tablet-mode.spec.ts</c> checks this list against what the pages call.
/// </summary>
public static class TabletRoutes
{
    /// <summary>This computer's settings. A tablet reads them, and changes only whether it takes jobs.</summary>
    public const string Settings = "/api/node/settings";

    public static IReadOnlyList<string> All { get; } =
    [
        "GET /api/session",
        "GET /api/events",
        "GET /api/health",
        "GET /api/node",
        "GET /api/node/settings",
        "PUT /api/node/settings",
        "GET /api/peers",
        "GET /api/factory",
        "GET /api/jobs",
        "POST /api/jobs",
        "GET /api/jobs/{id}",
        "GET /api/jobs/{id}/events",
        "GET /api/jobs/{id}/output",
        "GET /api/jobs/{id}/artifacts",
        "GET /api/jobs/{id}/artifacts/{id}",
        "POST /api/jobs/{id}/cancel",
        "POST /api/jobs/{id}/retry",
        "GET /api/workflows",
        "GET /api/workflows/report-cards",
        "POST /api/workflows",
        "GET /api/workflows/templates",
        "GET /api/workflows/templates/{id}",
        "GET /api/workflows/{id}",
        "GET /api/workflows/{id}/notices",
        "GET /api/workflows/{id}/limits",
        "GET /api/workflows/{id}/resume",
        "POST /api/workflows/{id}/resume",
        "POST /api/workflows/{id}/restart",
        "POST /api/workflows/{id}/restart/{id}/cancel",
        "POST /api/workflows/{id}/dismiss",
        "POST /api/workflows/{id}/retry-email",
        "GET /api/workflows/{id}/artifacts/{id}/{id}",
        "GET /api/workflows/{id}/artifacts/{id}/{id}/preview",
        "GET /api/workflows/{id}/pauses/{card}",
        "PUT /api/workflows/{id}/pauses/{card}/draft",
        "POST /api/workflows/{id}/pauses/{card}/continue",
        "POST /api/workflows/{id}/pauses/{card}/decide",
        "POST /api/workflows/{id}/pauses/{card}/retry-email",
    ];

    private static readonly (string Method, string[] Segments)[] Allowed =
        [.. All.Select(route => route.Split(' ')).Select(parts => (parts[0], parts[1].Trim('/').Split('/')))];

    public static bool Allows(string method, PathString path)
    {
        var segments = (path.Value ?? "").Trim('/').Split('/');
        return Allowed.Any(route => string.Equals(route.Method, method, StringComparison.OrdinalIgnoreCase)
            && route.Segments.Length == segments.Length && route.Segments.Zip(segments).All(pair => Matches(pair.First, pair.Second)));
    }

    private static bool Matches(string pattern, string segment) => pattern switch
    {
        "{id}" => Guid.TryParse(segment, out _),
        "{card}" => int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out _),
        _ => string.Equals(pattern, segment, StringComparison.OrdinalIgnoreCase),
    };
}
