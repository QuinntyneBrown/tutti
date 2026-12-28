namespace Tutti.Node.Clients;

/// <summary>
/// The routes a client token reaches (L2-060): <c>GET /api/client</c> and the routes for the client's own jobs, which
/// their issues add (098, 104 cancel, 108). Every other <c>/api</c> route answers a token with <c>403</c>.
/// </summary>
public static class ClientRoutes
{
    private static readonly (string Method, string[] Segments)[] Allowed =
    [
        ("GET", ["api", "client"]),
        // L2-062: submit, list and read the client's own jobs; L2-067: cancel them. Retry stays an owner route.
        ("POST", ["api", "jobs"]),
        ("GET", ["api", "jobs"]),
        ("GET", ["api", "jobs", "{id}"]),
        ("GET", ["api", "jobs", "{id}", "events"]),
        // L2-083: tutti follow reads the output stream of the client's own jobs.
        ("GET", ["api", "jobs", "{id}", "output"]),
        ("GET", ["api", "jobs", "{id}", "artifacts"]),
        ("GET", ["api", "jobs", "{id}", "artifacts", "{artifactId}"]),
        ("POST", ["api", "jobs", "{id}", "cancel"]),
        // L2-317: the saved job templates the token may start.
        ("GET", ["api", "client", "job-templates"]),
        ("POST", ["api", "client", "job-templates", "{id}", "jobs"]),
        // L2-285: the saved workflows the token may start, and the runs it started.
        ("GET", ["api", "client", "workflows"]),
        ("POST", ["api", "client", "workflows", "{id}", "runs"]),
        ("GET", ["api", "client", "runs", "{id}"]),
        ("GET", ["api", "client", "runs", "{id}", "events"]),
    ];

    /// <summary>Every client route as <c>GET /api/jobs/{id}</c>: the routes the client API reference describes (L2-084).</summary>
    public static IReadOnlyList<string> All { get; } = Allowed.Select(a => $"{a.Method} /{string.Join('/', a.Segments)}").ToList();

    /// <summary>Whether a token may call <paramref name="method"/> on <paramref name="path"/>; <c>{id}</c> matches one segment.</summary>
    public static bool Allows(string method, PathString path)
    {
        var segments = (path.Value ?? "").Trim('/').Split('/');
        foreach (var (m, pattern) in Allowed)
        {
            if (!string.Equals(m, method, StringComparison.OrdinalIgnoreCase) || pattern.Length != segments.Length) continue;
            var match = true;
            for (var i = 0; i < pattern.Length && match; i++)
                match = pattern[i] is "{id}" or "{artifactId}" ? segments[i].Length > 0 : string.Equals(pattern[i], segments[i], StringComparison.OrdinalIgnoreCase);
            if (match) return true;
        }
        return false;
    }
}

/// <summary>The client a request signed in as, put on the request by <see cref="Security.ClientAuthentication"/>.</summary>
public static class ClientRequest
{
    private static readonly object Key = new();

    public static ClientToken? Client(this HttpContext context) => context.Items.TryGetValue(Key, out var c) ? c as ClientToken : null;

    internal static void SetClient(this HttpContext context, ClientToken client) => context.Items[Key] = client;
}
