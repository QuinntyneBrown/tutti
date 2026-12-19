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
        api.MapGet("/node", (CurrentNode current, AgentRegistry agents) =>
            current.Identity is { } id
                ? Results.Ok(new { nodeId = id.NodeId, name = id.Name, agents = agents.Statuses })
                : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable"));

        // L2-018 AC3 (storage); mesh and agents join in later slices (L2-054).
        api.MapGet("/health", (NodeHealth health) =>
        {
            var body = new { status = health.Overall, storage = health.Storage };
            return health.Overall == HealthState.Unhealthy
                ? Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable)
                : Results.Ok(body);
        });

        // L2-040 AC4: "Check again" re-runs the agent probe.
        api.MapPost("/node/agents/probe", async (AgentRegistry agents, CancellationToken ct) => Results.Ok(await agents.ProbeAllAsync(ct)));

        return api;
    }
}
