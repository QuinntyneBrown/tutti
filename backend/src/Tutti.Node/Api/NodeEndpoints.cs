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
        api.MapGroup("/github").RequireOwner().MapGet("/repositories", GitHubRepositories.Page);

        // L2-047: (re)issues the session and CSRF cookies, for example after the node restarts.
        api.MapGet("/session", (HttpContext context, LocalSession session) =>
        {
            session.Issue(context);
            return Results.NoContent();
        });

        // L2-018 AC2: this node's stable identity.
        // L2-028 AC1: and the probe result of each agent profile.
        // L2-022: and the capabilities it advertises.
        // L2-039 AC5, AC6: and its slots, accepting switch and CPU sample, for the Computers panel.
        api.MapGet("/node", (CurrentNode current, AgentRegistry agents, Settings.NodeCapabilities capabilities, Settings.NodeSettingsStore settings, Seams.ICpuSampler cpu, Power.StayAwake awake, Updates.UpdateWatch update) =>
            current.Identity is { } id
                ? Results.Ok(new
                {
                    nodeId = id.NodeId, name = id.Name, agents = agents.Statuses, capabilities = capabilities.All,
                    slots = settings.Current.Slots, accepting = settings.Current.Accepting,
                    cpu = cpu.ReadPercent(),
                    version = HealthReport.Version,
                    awake = awake.State, // L2-280
                    update = update.Waiting, // L2-279
                })
                : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable"));

        // L2-018 AC3, L2-054: storage, mesh and agents, and the roll-up; 503 only when storage is unhealthy.
        api.MapGet("/health", (HealthReport report) =>
        {
            var (overall, body) = report.Build();
            return overall == HealthState.Unhealthy
                ? Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable)
                : Results.Ok(body);
        });

        // L2-054: Prometheus counters for the mesh, the jobs and the claims.
        api.MapGet("/metrics", (Observability.PrometheusMetrics metrics) =>
            Results.Text(metrics.Render(), Observability.PrometheusMetrics.ContentType));

        // L2-008: the peers of the current factory, with their liveness (L2-009).
        api.MapGet("/peers", (Tutti.Node.Presence.PeerTable peers) => Results.Ok(peers.DisplaySnapshot()));

        // L2-024, L2-040: the owner's settings, with the capabilities they produce (L2-022).
        api.MapGet("/node/settings", (CurrentNode current, AgentRegistry agents, Settings.NodeSettingsStore settings, Settings.NodeCapabilities capabilities) =>
            current.Identity is null ? StorageUnavailable() : Results.Ok(SettingsBody(settings.Current, capabilities, agents)));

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
                return Results.Ok(SettingsBody(settings.Save(parsed, acceptingChosen), capabilities, agents));
            }
        });

        // L2-310: only the owner may initiate a factory-wide clear.
        api.MapGroup("/node/job-history").RequireOwner().MapDelete("", (CurrentNode current, Ledger.LocalLedger ledger) =>
        {
            if (current.Identity is null) return StorageUnavailable();
            ledger.Record(new Ledger.HistoryCleared { JobId = Guid.NewGuid() });
            return Results.NoContent();
        });

        // L2-279: "Update now" stops the wait for running jobs; they are requeued as on any stop.
        api.MapPost("/node/update/now", (Updates.UpdateWatch update) => update.InstallNow() ? Results.Accepted() : Results.NoContent());

        var updates = api.MapGroup("/node/update").RequireOwner();
        updates.MapGet("/status", Updates.SourceUpdateStatus.ReadAsync);
        updates.MapPost("/terminal", (Hosting.HostTerminal terminal, CancellationToken ct) => Open(terminal, ct, true));

        // L2-307: a terminal on this computer. The body is ignored, and a paired tablet never gets here (TabletRoutes).
        api.MapGroup("/node/terminal").RequireOwner().MapPost("", (Hosting.HostTerminal terminal, CancellationToken ct) => Open(terminal, ct, false));

        static async Task<IResult> Open(Hosting.HostTerminal terminal, CancellationToken ct, bool update) =>
            await terminal.OpenAsync(ct, update) switch
            {
                Hosting.TerminalOpening.Opened => Results.NoContent(),
                Hosting.TerminalOpening.NoDesktop => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Couldn't open a terminal",
                    detail: "Tutti has no macOS or Windows desktop to show it on. Sign in on this computer and start Tutti again."),
                _ => Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "Couldn't open a terminal",
                    detail: "This computer didn't open it. Try again, or open one yourself."),
            };

        // L2-040 AC4: "Check again" re-runs the agent probe.
        api.MapPost("/node/agents/probe", async (AgentRegistry agents, CancellationToken ct) => Results.Ok(await agents.ProbeAllAsync(ct)));

        return api;
    }

    private static IResult StorageUnavailable() =>
        Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");

    private static object SettingsBody(Settings.NodeSettings s, Settings.NodeCapabilities capabilities, AgentRegistry agents) => new
    {
        name = s.Name,
        accepting = s.Accepting,
        slots = s.Slots,
        labels = s.Labels,
        agentPriority = s.Agents.Select(a => a.Name),
        agents = s.Agents.Select(a => new
        {
            name = a.Name,
            defaultModel = a.DefaultModel,
            timeoutSeconds = a.TimeoutSeconds,
            stallMinutes = a.StallMinutes,
            toolStallMinutes = a.ToolStallMinutes,
            tiers = ModelTiers.ToSlugMap(a.Tiers),
            defaultTiers = ModelTiers.ToSlugMap(agents.Find(a.Name)?.ModelTiers ?? ModelTiers.Empty),
        }),
        capabilities = capabilities.All,
        consentedAt = s.ConsentedAt, // L2-049: when the owner first turned accepting on
        retentionDays = s.RetentionDays, // L2-019
        stayAwake = s.StayAwake, stayAwakeAbove = s.StayAwakeAbove, // L2-280
    };
}
