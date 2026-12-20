using Tutti.Node.Agents;
using Tutti.Node.Health;
using Tutti.Node.Security;
using Tutti.Node.Storage;

namespace Tutti.Node.Api;

public static class NodeEndpoints
{
    public static RouteGroupBuilder MapNodeEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/ping", () => Results.Ok());

        // L2-047: (re)issues the session and CSRF cookies, for example after the node restarts.
        api.MapGet("/session", (HttpContext context, LocalSession session) =>
        {
            session.Issue(context);
            return Results.NoContent();
        });

        // L2-018 AC2: this node's stable identity.
        // L2-028 AC1: and the probe result of each agent profile.
        // L2-022: and the capabilities it advertises.
        api.MapGet("/node", (CurrentNode current, AgentRegistry agents, Settings.NodeCapabilities capabilities) =>
            current.Identity is { } id
                ? Results.Ok(new { nodeId = id.NodeId, name = id.Name, agents = agents.Statuses, capabilities = capabilities.All })
                : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable"));

        // L2-018 AC3 (storage); mesh and agents join in later slices (L2-054).
        api.MapGet("/health", (NodeHealth health, Tutti.Node.Mesh.MeshNetworkStatus mesh) =>
        {
            var network = mesh.Current;
            var overall = health.Overall == HealthState.Healthy && network.Mode is Tutti.Node.Mesh.MeshModes.Isolated or Tutti.Node.Mesh.MeshModes.InterfaceNotFound
                ? HealthState.Degraded
                : health.Overall;
            var body = new
            {
                status = overall,
                storage = health.Storage,
                mesh = new { mode = network.Mode, interfaces = network.Interfaces.Select(i => new { name = i.Name, address = i.Address.ToString() }), error = network.Error },
            };
            return health.Overall == HealthState.Unhealthy
                ? Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable)
                : Results.Ok(body);
        });

        // L2-008: the peers of the current factory, with their liveness (L2-009).
        api.MapGet("/peers", (Tutti.Node.Presence.PeerTable peers) => Results.Ok(peers.Snapshot()));

        // L2-024, L2-040: the owner's settings, with the capabilities they produce (L2-022).
        api.MapGet("/node/settings", (CurrentNode current, Settings.NodeSettingsStore settings, Settings.NodeCapabilities capabilities) =>
            current.Identity is null ? StorageUnavailable() : Results.Ok(SettingsBody(settings.Current, capabilities)));

        api.MapPut("/node/settings", async (HttpContext context, CurrentNode current, AgentRegistry agents,
            Settings.NodeSettingsStore settings, Settings.NodeCapabilities capabilities) =>
        {
            if (current.Identity is null) return StorageUnavailable();
            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var (parsed, errors) = Settings.NodeSettingsParser.Parse(document!.RootElement, settings.Current, agents.Profiles.Select(p => p.Name).ToList());
                if (parsed is null) return Results.ValidationProblem(errors, title: "The settings are not valid");
                var acceptingChosen = document.RootElement.TryGetProperty("accepting", out var a) && a.ValueKind != System.Text.Json.JsonValueKind.Null;
                return Results.Ok(SettingsBody(settings.Save(parsed, acceptingChosen), capabilities));
            }
        });

        // L2-040 AC4: "Check again" re-runs the agent probe.
        api.MapPost("/node/agents/probe", async (AgentRegistry agents, CancellationToken ct) => Results.Ok(await agents.ProbeAllAsync(ct)));

        return api;
    }

    private static IResult StorageUnavailable() =>
        Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");

    private static object SettingsBody(Settings.NodeSettings s, Settings.NodeCapabilities capabilities) => new
    {
        name = s.Name,
        accepting = s.Accepting,
        slots = s.Slots,
        kinds = s.Kinds.Select(k => k.ToString().ToLowerInvariant()),
        labels = s.Labels,
        agents = s.Agents.Select(a => new { name = a.Name, defaultModel = a.DefaultModel, timeoutSeconds = a.TimeoutSeconds }),
        capabilities = capabilities.All,
        consentedAt = s.ConsentedAt, // L2-049: when the owner first turned accepting on
    };
}
