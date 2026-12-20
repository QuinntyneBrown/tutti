using System.Text.Json;
using Tutti.Node.Security;
using Tutti.Node.Settings;

namespace Tutti.Node.Api;

/// <summary>
/// The Network section of Settings (L2-076): the address client programs use, and the owner's switch for home
/// network access. Owner routes: a client token gets 403, and the home network never reaches them.
/// </summary>
public static class NetworkEndpoints
{
    /// <summary>What the Network section shows. <c>hostname</c> is <c>&lt;name&gt;.local</c>; <c>address</c> the IPv4 fallback.</summary>
    public sealed record NetworkBody(string? Hostname, string? Address, int Port, string? Wifi, bool HomeNetwork);

    public static RouteGroupBuilder MapNetworkEndpoints(this RouteGroupBuilder api)
    {
        var network = api.MapGroup("/node/network").RequireOwner();

        network.MapGet("", async (HostNetwork host, HomeNetworkStore store, CancellationToken ct) => Results.Ok(await BodyAsync(host, store, ct)));

        network.MapPut("", async (HttpContext context, HostNetwork host, HomeNetworkStore store, CancellationToken ct) =>
        {
            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var root = document!.RootElement;
                var errors = new Dictionary<string, string[]>();
                if (root.ValueKind != JsonValueKind.Object) errors[""] = ["The body must be a JSON object."];
                else
                {
                    foreach (var p in root.EnumerateObject())
                        if (p.Name != "homeNetwork") errors[p.Name] = ["Unknown property."];
                    if (!root.TryGetProperty("homeNetwork", out var on) || on.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        errors["homeNetwork"] = ["Must be true or false."];
                }
                if (errors.Count > 0) return Results.ValidationProblem(errors, title: "The network settings are not valid");
                store.Set(root.GetProperty("homeNetwork").GetBoolean());
                return Results.Ok(await BodyAsync(host, store, ct));
            }
        });

        return api;
    }

    private static async Task<NetworkBody> BodyAsync(HostNetwork host, HomeNetworkStore store, CancellationToken ct)
    {
        var info = await host.ReadAsync(ct);
        return new NetworkBody(info.Name is null ? null : $"{info.Name}.local", info.Address?.ToString(), HostNetwork.Port, info.WifiName, store.On);
    }
}
