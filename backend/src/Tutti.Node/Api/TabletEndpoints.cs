using System.Text.Json;
using Tutti.Node.Clients;
using Tutti.Node.Seams;
using Tutti.Node.Security;
using Tutti.Node.Settings;

namespace Tutti.Node.Api;

/// <summary>
/// Pairing a tablet (L2-304). The owner's routes make and end a code, list the tablets and remove one.
/// <c>POST /api/pairing</c> is for a device on the home network that isn't paired: with the right code it gets the
/// cookie that says which tablet it is.
/// </summary>
public static class TabletEndpoints
{
    /// <summary>The realtime scope of the Tablets part of Settings.</summary>
    public const string Scope = "tablets";

    public sealed record TabletsBody(PairingCode? Code, IReadOnlyList<PairedTablet> Tablets);

    public static RouteGroupBuilder MapTabletEndpoints(this RouteGroupBuilder api)
    {
        var owner = api.MapGroup("/node/tablets").RequireOwner();
        owner.MapGet("", (PairedTablets tablets) => Results.Ok(new TabletsBody(tablets.CurrentCode, tablets.List())));

        owner.MapPost("/code", (PairedTablets tablets, HomeNetworkStore network, IRealtimeNotifier notifier) =>
        {
            if (!network.On)
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Home network access is off",
                    detail: "Turn on Home network first. Then you can pair a tablet.");
            var code = tablets.NewCode();
            notifier.Publish([Scope]);
            return Results.Ok(code);
        });

        owner.MapDelete("/code", (PairedTablets tablets, IRealtimeNotifier notifier) =>
        {
            tablets.EndCode();
            notifier.Publish([Scope]);
            return Results.NoContent();
        });

        owner.MapDelete("/{id:guid}", (Guid id, PairedTablets tablets, IRealtimeNotifier notifier, ILogger<PairedTablets> logger) =>
        {
            if (!tablets.Remove(id)) return Results.NotFound();
            logger.LogInformation("Removed the paired tablet {Id}", id);
            notifier.Publish([Scope]);
            return Results.NoContent();
        });

        api.MapPost("/pairing", async (HttpContext context, PairedTablets tablets, IRealtimeNotifier notifier, ILogger<PairedTablets> logger) =>
        {
            // This computer has the app already.
            if (HomeNetworkGuard.DeviceOf(context) != DeviceKind.New) return Results.NotFound();
            var (document, error) = await JsonBody.ReadAsync(context, limit: 4 * 1024);
            if (error is not null) return error;
            using (document)
            {
                var root = document!.RootElement;
                var code = new string(Text(root, "code").Where(c => !char.IsWhiteSpace(c)).ToArray());
                var secret = tablets.Pair(code, PairedTablets.NormalizeName(Text(root, "name")));
                notifier.Publish([Scope]);
                if (secret is null)
                {
                    logger.LogWarning("Refused a wrong pairing code from {Address}", HomeNetworkGuard.ClientAddress(context));
                    return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "That code doesn't work",
                        detail: "Check it, or make a new one on the computer.");
                }
                logger.LogInformation("Paired a tablet at {Address}", HomeNetworkGuard.ClientAddress(context));
                HomeNetworkGuard.SetDeviceCookie(context.Response, secret);
                return Results.NoContent();
            }
        });
        return api;
    }

    private static string Text(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
}
