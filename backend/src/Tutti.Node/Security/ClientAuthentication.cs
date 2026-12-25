using System.Collections.Concurrent;
using Tutti.Node.Clients;
using Tutti.Node.Seams;
using Tutti.Node.Hosting;

namespace Tutti.Node.Security;

/// <summary>
/// Signs in client programs (L2-060). An <c>/api</c> request with an <c>Authorization</c> header is a client request:
/// it must carry <c>Bearer &lt;token&gt;</c> for an active token, or it gets <c>401</c>. A signed-in client reaches only
/// the client routes (<see cref="ClientRoutes"/>), and <c>403</c> everywhere else. After 10 failed checks from one
/// address within 60 s, that address gets <c>429</c> for 60 s. The token itself is never logged.
/// </summary>
public sealed class ClientAuthentication(RequestDelegate next, ClientTokenStore tokens, SignInLimiter limiter, IRealtimeNotifier notifier, WebHostOptions web)
{
    public const string Challenge = "Bearer realm=\"tutti\"";
    public const string InvalidChallenge = "Bearer realm=\"tutti\", error=\"invalid_token\"";
    public const string AddressParameter = "access_token";

    /// <summary>The event stream of a job (L2-070) or a run (L2-285) asked for as a stream: the only request that may carry the token in its address.</summary>
    private static bool IsStreamRoute(HttpRequest request) =>
        Api.JobEndpoints.IsStreamRequest(request)
        && (request.Path.Value ?? "").Trim('/').Split('/') is [.., var id, "events"] path && Guid.TryParse(id, out _)
        && path[..^2] is ["api", "jobs"] or ["api", "client", "runs"];

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var inAddress = request.Query.TryGetValue(AddressParameter, out var addressToken) ? addressToken.ToString() : null;
        if (!request.Path.StartsWithSegments("/api") || (request.Headers.Authorization.Count == 0 && inAddress is null))
        {
            await next(context);
            return;
        }

        // L2-070 AC2: a token in the address is for stream requests only, which a browser's EventSource cannot give a header.
        if (inAddress is not null && !IsStreamRoute(request))
        {
            context.Response.Headers.WWWAuthenticate = InvalidChallenge;
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Put the token in the Authorization header",
                detail: "Only an event stream takes the token in its address.").ExecuteAsync(context);
            return;
        }

        var address = HomeNetworkGuard.ClientAddress(context); // each device on the home network counts on its own (L2-076)
        if (limiter.LockedFor(address) is { } wait)
        {
            WebOrigins.AllowAuthenticationError(context, tokens, web);
            context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)).ToString();
            await Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many failed sign-ins",
                detail: "Wait a minute, then try again with a valid token.").ExecuteAsync(context);
            return;
        }

        var header = request.Headers.Authorization.ToString();
        var token = request.Headers.Authorization.Count == 0 ? inAddress
            : header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header["Bearer ".Length..].Trim() : null;
        var client = token is null ? null : tokens.Authenticate(token);
        if (client is null)
        {
            limiter.Failed(address);
            WebOrigins.AllowAuthenticationError(context, tokens, web);
            context.Response.Headers.WWWAuthenticate = InvalidChallenge;
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid token",
                detail: "This token is not valid. Ask the owner of the computer for a new one.").ExecuteAsync(context);
            return;
        }

        context.SetClient(client);
        if (tokens.Touch(client.Id)) notifier.Publish([Api.ClientTokenEndpoints.Scope]);

        if (!ClientRoutes.Allows(request.Method, request.Path))
        {
            await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Client tokens can't use this route",
                detail: "This route is for the owner, in the Tutti app on this computer.").ExecuteAsync(context);
            return;
        }

        await next(context);
    }
}

/// <summary>Counts failed token checks per address (L2-060 AC3): 10 within 60 s lock the address out for 60 s.</summary>
public sealed class SignInLimiter(TimeProvider time)
{
    public const int MaxFailures = 10;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    private const int MaxAddresses = 10_000;

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    private sealed class Entry
    {
        public readonly Queue<DateTimeOffset> Failures = new();
        public DateTimeOffset LockedUntil;
    }

    /// <summary>How long the address stays locked out, or null when it is not.</summary>
    public TimeSpan? LockedFor(string address)
    {
        if (!_entries.TryGetValue(address, out var entry)) return null;
        lock (entry)
        {
            var left = entry.LockedUntil - time.GetUtcNow();
            return left > TimeSpan.Zero ? left : null;
        }
    }

    public void Failed(string address)
    {
        if (_entries.Count >= MaxAddresses) Prune();
        var entry = _entries.GetOrAdd(address, _ => new Entry());
        var now = time.GetUtcNow();
        lock (entry)
        {
            entry.Failures.Enqueue(now);
            while (entry.Failures.Count > 0 && now - entry.Failures.Peek() >= Window) entry.Failures.Dequeue();
            if (entry.Failures.Count >= MaxFailures)
            {
                entry.LockedUntil = now + Window;
                entry.Failures.Clear();
            }
        }
    }

    private void Prune()
    {
        var now = time.GetUtcNow();
        foreach (var (address, entry) in _entries)
            lock (entry)
                if (entry.LockedUntil <= now && (entry.Failures.Count == 0 || now - entry.Failures.Last() >= Window))
                    _entries.TryRemove(address, out _);
    }
}
