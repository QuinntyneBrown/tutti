using Tutti.Node.Telemetry;
using Tutti.Node.Realtime;
using System.Net.Sockets;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.FileProviders;
using Tutti.Node.Adapters;
using Tutti.Node.Agents;
using Tutti.Node.Api;
using Tutti.Node.Health;
using Tutti.Node.Identity;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Seams;
using Tutti.Node.Security;
using Tutti.Node.Storage;
using Tutti.Node.Worker;
using Tutti.Node.Workspaces;

namespace Tutti.Node.Hosting;

/// <summary>Builds and starts the node's web host: the /api endpoints and the Angular UI, on loopback only.</summary>
public static class NodeApp
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var web = builder.Configuration.GetSection(WebHostOptions.Section).Get<WebHostOptions>() ?? new WebHostOptions();

        // L2-042 AC1: listen on 127.0.0.1 and [::1] only, never on a LAN address.
        builder.WebHost.ConfigureKestrel(k => k.ListenLocalhost(web.Port));
        builder.Services.AddSingleton(web);
        builder.Services.AddSingleton(TimeProvider.System); // L2-057: every clock read goes through TimeProvider
        builder.Services.ConfigureHttpJsonOptions(o => LedgerJson.ConfigurePublic(o.SerializerOptions));

        // L2-018: per-user storage, opened before anything else starts.
        builder.Services.AddSingleton<IAppDataPaths>(sp =>
            AppDataPaths.FromOptions(sp.GetRequiredService<IConfiguration>().GetSection(DataOptions.Section).Get<DataOptions>() ?? new DataOptions()));
        builder.Services.AddSingleton<NodeDatabase>();
        builder.Services.AddSingleton<NodeIdentityStore>();
        builder.Services.AddSingleton<CurrentNode>();
        // L2-053: JSON logs in <data>/logs, rolled daily and kept 14 days; JSON on the console too when it is redirected.
        var logging = builder.Configuration.GetSection(Observability.LogOptions.Section).Get<Observability.LogOptions>() ?? new Observability.LogOptions();
        var jsonConsole = logging.JsonConsole(Console.IsOutputRedirected);
        if (jsonConsole) builder.Logging.ClearProviders();
        builder.Services.AddSingleton<ILoggerProvider>(sp => new Observability.JsonLogProvider(
            logging, sp.GetRequiredService<IAppDataPaths>(), sp.GetRequiredService<CurrentNode>(), sp.GetRequiredService<TimeProvider>(), jsonConsole ? Console.Out : null));
        builder.Services.AddSingleton<NodeHealth>();
        builder.Services.AddHostedService<StorageStartup>();
        builder.Services.AddSingleton<Observability.IssuePublisher>();
        builder.Services.AddSingleton<Observability.IssueStore>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Observability.IssueStore>());
        builder.Services.AddSingleton(sp => TelemetryOptions.Load(sp.GetRequiredService<IConfiguration>()));
        builder.Services.AddSingleton<ICommandHandler, NodeCommands>();
        builder.Services.AddSingleton<CommandSlot>();
        builder.Services.AddSingleton<ICommandReceiver>(sp => sp.GetRequiredService<CommandSlot>());
        builder.Services.AddSingleton<TelemetryLink>();
        builder.Services.AddSingleton<FailureEvents>();
        builder.Services.AddHostedService<FailureObserver>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<TelemetryLink>());
        builder.Services.AddSingleton<MachineSource>();
        builder.Services.AddSingleton<IStateSource>(sp => sp.GetRequiredService<MachineSource>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<MachineSource>());
        builder.Services.AddSingleton<WorkSource>();
        builder.Services.AddSingleton<IStateSource>(sp => sp.GetRequiredService<WorkSource>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<WorkSource>());
        builder.Services.AddHostedService<CyclicPublisher>();
        builder.Services.AddSingleton(sp => new LocalSession(sp.GetRequiredService<ISecretStore>()));
        builder.Services.AddSingleton<Tutti.Node.Clients.ClientTokenStore>(); // L2-059: this computer's client tokens
        builder.Services.AddSingleton<Tutti.Node.Clients.PairedTablets>(); // L2-304
        builder.Services.AddSingleton<SignInLimiter>(); // L2-060: 10 failed token checks a minute per address
        // L2-016: the job ledger.
        builder.Services.AddSingleton<LedgerClock>();
        builder.Services.AddSingleton<LedgerStore>();
        builder.Services.AddSingleton<ArtifactStore>();
        builder.Services.AddSingleton<ArtifactLibrary>();
        builder.Services.AddSingleton<ArtifactTransfers>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<ArtifactTransfers>());
        builder.Services.AddHostedService<ArtifactReplication>();
        builder.Services.AddSingleton<LocalLedger>();
        builder.Services.AddSingleton<JobQueries>();
        builder.Services.AddSingleton<JobSubmission>();
        builder.Services.AddSingleton<JobTemplates>();
        builder.Services.AddSingleton<ClientJobTemplates>();
        builder.Services.AddSingleton<Workflows.WorkSchedules>();
        builder.Services.AddSingleton<Workflows.WorkflowSchedules>();
        builder.Services.AddSingleton<Workflows.WorkflowStore>();
        builder.Services.AddSingleton<Workflows.Interventions>();
        builder.Services.AddSingleton<Workflows.WorkflowScores>();
        builder.Services.AddSingleton<Workflows.WorkflowFacts>();
        builder.Services.AddSingleton<Workflows.WorkflowNotices>();
        builder.Services.AddSingleton<Workflows.WorkflowTaskStore>();
        builder.Services.AddSingleton<Workflows.IssueReview>();
        builder.Services.AddSingleton<Workflows.WorkflowTasks>();
        builder.Services.AddSingleton<Workflows.WorkflowTemplates>();
        builder.Services.AddSingleton<Workflows.TemplateImprovements>();
        builder.Services.AddSingleton<Workflows.WorkflowChaining>();
        builder.Services.AddSingleton<Workflows.WorkflowService>();
        builder.Services.AddSingleton<Workflows.WorkflowReports>();
        builder.Services.AddSingleton<Workflows.WorkflowRestarts>();
        builder.Services.AddHostedService<Workflows.ReportReferences>();
        builder.Services.AddSingleton<Workflows.WorkflowEmailSettings>();
        builder.Services.AddSingleton<Workflows.WorkflowNotifications>();
        builder.Services.AddSingleton<Workflows.WorkflowEvents>();
        builder.Services.AddSingleton<Workflows.WorkflowBudgets>();
        builder.Services.AddSingleton<Workflows.IWorkflowMailer, WorkflowMailer>();
        builder.Services.AddSingleton<IdempotencyKeys>();
        builder.Services.AddSingleton<Callbacks.CallbackSecrets>(); // L2-073
        builder.Services.AddSingleton<IHostResolver, Adapters.SystemHostResolver>();
        // L2-076: the Network section's address and the switch for home network access.
        builder.Services.AddSingleton<Settings.WifiReader>();
        builder.Services.AddSingleton<Settings.WifiStatus>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Settings.WifiStatus>());
        builder.Services.AddSingleton<Settings.HostNetwork>();
        builder.Services.AddSingleton<Settings.HomeNetworkStore>();
        builder.Services.AddSingleton<Settings.LocalAuthority>(); // L2-077
        builder.Services.AddSingleton<ICallbackTransport, Adapters.HttpCallbackTransport>();
        builder.Services.AddSingleton<Callbacks.CallbackSender>();
        builder.Services.AddSingleton<Workflows.PauseDecisions>(); // L2-286
        builder.Services.AddSingleton<Workflows.ClientRuns>(); // L2-285
        builder.Services.AddHostedService<Callbacks.RunCallbacks>();
        builder.Services.AddSingleton<Callbacks.CallbackDispatcher>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Callbacks.CallbackDispatcher>());
        builder.Services.AddSingleton<Clients.ClientStreams>(); // L2-070
        builder.Services.AddSingleton<Api.JobEventStream>();
        // L2-028: agent profiles; ADR-0002: every child process goes through IProcessRunner.
        builder.Services.AddSingleton<IProcessRunner, ProcessRunner>();
        builder.Services.AddSingleton<IProcessEnvironment, SystemEnvironment>();
        builder.Services.AddSingleton<HostTerminal>(); // L2-307
        builder.Services.AddSingleton<AgentResolver>();
        builder.Services.AddSingleton<AgentRegistry>();
        builder.Services.AddSingleton<Verification>();
        builder.Services.AddHostedService<AgentProbeService>();
        // L2-029: job workspaces.
        builder.Services.AddSingleton<IWorkspaceProvider, WorkspaceProvider>();
        builder.Services.AddSingleton<IDiskSpace, DriveDiskSpace>();
        builder.Services.AddSingleton<ICpuSampler, SystemCpuSampler>();
        builder.Services.AddSingleton<ISleepBlocker, SystemSleepBlocker>();
        builder.Services.AddSingleton<IPowerSource, SystemPowerSource>();
        builder.Services.AddSingleton<Updates.UpdateWatch>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Updates.UpdateWatch>()); // L2-279
        builder.Services.AddSingleton<Power.StayAwake>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Power.StayAwake>()); // L2-280
        builder.Services.AddSingleton<JobWorkspaces>();
        builder.Services.AddSingleton<WorkspaceJanitor>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<WorkspaceJanitor>());
        // L2-030: the local job worker.
        builder.Services.AddSingleton<IAgentRunner, AgentRunner>();
        builder.Services.AddSingleton<OutputLog>();
        builder.Services.AddHostedService<OutputJanitor>(); // L2-019: output logs are kept 7 days
        // L2-048: credentials are masked in output, results and every log message.
        builder.Services.AddSingleton<Redactor>();
        builder.Services.AddSingleton(RedactingLoggerFactory.Create);
        // L2-024, L2-022: the owner's settings and the capabilities the node advertises.
        builder.Services.AddSingleton<Tutti.Node.Settings.NodeSettingsStore>();
        builder.Services.AddSingleton<Tutti.Node.Settings.AccessRoom>();
        builder.Services.AddSingleton<Tutti.Node.Settings.JobFolders>(); // L2-288
        builder.Services.AddSingleton<Tutti.Node.Settings.SignIns>(); // L2-289
        builder.Services.AddHostedService<Tutti.Node.Settings.SignInStartup>();
        builder.Services.AddSingleton<Tutti.Node.Settings.ToolServers>(); // L2-290
        builder.Services.AddSingleton<Tutti.Node.Tools.ToolProcesses>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Tutti.Node.Tools.ToolProcesses>());
        builder.Services.AddSingleton<Tutti.Node.Tools.IToolTransport, Tutti.Node.Tools.ToolTransport>();
        builder.Services.AddSingleton<Tutti.Node.Tools.ToolSessions>();
        builder.Services.AddSingleton<Tutti.Node.Settings.NodeCapabilities>();
        builder.Services.AddSingleton<Tutti.Node.Scheduling.UnrunnableJobs>();
        builder.Services.AddSingleton<IJobInputs, JobInputs>(); // L2-287
        builder.Services.AddSingleton<JobWorker>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<JobWorker>());
        builder.Services.AddHostedService<Tutti.Node.Scheduling.LeaseMonitor>(); // L2-025: requeue the runs of silent nodes
        // L2-033: changed scopes fan out to /api/events subscribers.
        builder.Services.AddSingleton<RealtimeHub>();
        builder.Services.AddSingleton<IRealtimeNotifier, RealtimeNotifier>();
        builder.Services.AddHostedService<LedgerChangeFeed>();
        builder.Services.AddHostedService<FactoryChangeFeed>(); // issue 067: the page follows membership
        // L2-010: interface selection at start; the socket opens when the mesh is first used.
        builder.Services.AddSingleton(sp =>
            sp.GetRequiredService<IConfiguration>().GetSection(MeshOptions.Section).Get<MeshOptions>() ?? new MeshOptions());
        builder.Services.AddSingleton<INetworkInterfaces, SystemNetworkInterfaces>();
        builder.Services.AddSingleton<INetworkEvents, SystemNetworkEvents>(); // L2-044
        builder.Services.AddSingleton<Tutti.Node.Presence.AnnounceSignal>();
        builder.Services.AddSingleton<NetworkChangeMonitor>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<NetworkChangeMonitor>());
        builder.Services.AddSingleton<MeshNetworkStatus>();
        builder.Services.AddHostedService<MeshNetworkStartup>();
        builder.Services.AddSingleton<IMeshTransport>(sp => UdpMeshTransport.Open(
            sp.GetRequiredService<MeshOptions>(), sp.GetRequiredService<MeshNetworkStatus>().Current, sp.GetRequiredService<ILogger<UdpMeshTransport>>()));
        // L2-008, L2-009: factory membership, presence and the peer list.
        builder.Services.AddSingleton<Tutti.Node.Factory.CurrentFactory>();
        builder.Services.AddSingleton<Tutti.Node.Presence.PeerTable>();
        builder.Services.AddSingleton<Tutti.Node.Presence.ComputerNames>();
        builder.Services.AddSingleton<Tutti.Node.Presence.LocalAnnouncement>();
        builder.Services.AddSingleton<MeshMetrics>();
        // L2-054: health roll-up and Prometheus metrics.
        builder.Services.AddSingleton<HealthReport>();
        builder.Services.AddSingleton<Tutti.Node.Observability.NodeMetrics>();
        builder.Services.AddSingleton<Tutti.Node.Observability.PrometheusMetrics>();
        builder.Services.AddSingleton<SequenceCounter>();
        builder.Services.AddSingleton<MeshSession>();
        builder.Services.AddSingleton<Tutti.Node.Output.RemoteOutputPublisher>();
        builder.Services.AddSingleton<Tutti.Node.Output.RemoteOutputClient>();
        builder.Services.AddHostedService<Tutti.Node.Output.RemoteOutputAttachment>(); // L2-038 AC1: output from peers
        builder.Services.AddSingleton<ISecretStore>(sp => Adapters.SecretStores.ForCurrentPlatform(
            sp.GetRequiredService<IAppDataPaths>(), sp.GetRequiredService<ILoggerFactory>()));
        builder.Services.AddSingleton<Tutti.Node.Factory.FactoryService>();
        builder.Services.AddSingleton<Tutti.Node.Factory.JoinAttemptLimiter>();
        builder.Services.AddSingleton<Tutti.Node.Factory.SecretRotationService>();
        builder.Services.AddSingleton<Tutti.Node.Factory.LeaveService>();
        builder.Services.AddHostedService<Tutti.Node.Factory.FactoryRestore>(); // L2-004: rejoin after a restart
        // L2-017, L2-020 AC1: new ledger events go to every peer; events from peers pass the gate (L2-046).
        builder.Services.AddSingleton<RemoteEventGate>();
        builder.Services.AddSingleton<LedgerReplicator>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<LedgerReplicator>());
        builder.Services.AddSingleton<AntiEntropy>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<AntiEntropy>());
        builder.Services.AddSingleton<FactoryDiagnostics>();
        builder.Services.AddSingleton<Tutti.Node.Presence.DirectChecks>();
        builder.Services.AddScoped<Scheduling.DurationEstimator>();
        builder.Services.AddScoped<Scheduling.WorkflowProjection>();
        builder.Services.AddScoped<Scheduling.QueueForecast>();
        builder.Services.AddSingleton<Scheduling.CapacityHistory>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<Scheduling.CapacityHistory>());
        builder.Services.AddSingleton<RecoveryHistory>(); // L2-017
        builder.Services.AddHostedService<Workflows.WorkflowScheduler>();
        builder.Services.AddHostedService<Workflows.WorkflowEmailDispatcher>();
        builder.Services.AddHostedService<LedgerCompaction>(); // L2-019
        builder.Services.AddHostedService<Tutti.Node.Presence.PresenceService>();
        // L2-041: one node per user, and a graceful stop. NodeShutdown is registered last so the host stops it first,
        // while presence, replication and storage are still up; the host's own timeout leaves room for its grace.
        var service = builder.Configuration.GetSection(ServiceOptions.Section).Get<ServiceOptions>() ?? new ServiceOptions();
        builder.Services.AddSingleton(service);
        builder.Services.AddSingleton<InstanceLock>();
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = service.StopGrace + NodeShutdown.StopTimeout + TimeSpan.FromSeconds(10));
        builder.Services.AddHostedService(sp => new StopEventListener(service.StopEvent, sp.GetRequiredService<IHostApplicationLifetime>(), sp.GetRequiredService<ILogger<StopEventListener>>()));
        builder.Services.AddHostedService<NodeShutdown>();
        configure?.Invoke(builder);

        var app = builder.Build();
        var webRoot = Path.GetFullPath(web.Root ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"));
        Directory.CreateDirectory(webRoot);
        var files = new PhysicalFileProvider(webRoot);
        var shell = new AppShell(files, app.Services.GetRequiredService<LocalSession>());

        // L2-076: what the gateway passes on from the home network needs a token, or is a paired tablet (L2-304).
        app.UseMiddleware<HomeNetworkGuard>();
        // L2-047: Host, Origin and CSRF checks plus security headers.
        app.UseMiddleware<LocalApiProtection>();
        app.UseMiddleware<WebOriginPreflight>(); // L2-078: a web app's preflight, before any sign-in
        app.UseMiddleware<ClientAuthentication>(); // L2-060: Bearer tokens for client programs
        app.UseMiddleware<WebOriginCheck>(); // L2-078: a client's own web app origins
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new ShellHidingFileProvider(files),
            // L2-266: the browser asks again for the manifest and the service worker, so a redeploy takes effect at once.
            OnPrepareResponse = response =>
            {
                if (response.File.Name is "sw.js" or "manifest.webmanifest")
                    response.Context.Response.Headers.CacheControl = "no-cache";
            },
        });

        app.MapIssueEndpoints();
        app.MapGroup("/api").MapNodeEndpoints().MapDiagnostics().MapJobEndpoints().MapJobTemplateEndpoints().MapWorkflowEndpoints().MapEventEndpoints().MapFactoryEndpoints().MapClientTokenEndpoints().MapJobAccessEndpoints().MapClientEndpoints().MapClientJobTemplateEndpoints().MapClientWorkflowEndpoints().MapNetworkEndpoints().MapTabletEndpoints();
        app.MapJobTools(); // L2-290: a running agent's way to the tool servers of its job
        app.MapGroup("/artifacts").RequireOwner().MapGet("/{id:guid}/content", LibraryEndpoints.SharedDownload);
        app.MapFallback("/api/{**path}", () => Results.NotFound());

        // L2-042 AC2: "/" and any other path is a client-side route, so it gets the app shell.
        app.MapGet("/", shell.ServeAsync);
        app.MapFallback(shell.ServeAsync);

        if (!files.GetFileInfo("index.html").Exists)
            app.Logger.LogWarning("No UI build found in {WebRoot}; run `npm run build` in frontend", webRoot);

        return app;
    }

    /// <summary>Starts the host. Returns false, after logging why, when it cannot start (L2-041 AC3, L2-042 AC3).</summary>
    public static async Task<bool> TryStartAsync(WebApplication app, CancellationToken cancellationToken = default) =>
        await StartAsync(app, cancellationToken) == StartResult.Started;

    /// <summary>
    /// Takes the per-user instance lock (L2-041 AC3), then starts the host. A second instance logs
    /// "Tutti is already running" and starts nothing; a port in use is logged with the setting to change (L2-042 AC3).
    /// </summary>
    public static async Task<StartResult> StartAsync(WebApplication app, CancellationToken cancellationToken = default)
    {
        var instance = app.Services.GetRequiredService<InstanceLock>();
        if (!instance.TryAcquire())
        {
            app.Logger.LogWarning("Tutti is already running for this user (it holds {Lock}), so this copy exits. Open the running one instead.", instance.Path);
            return StartResult.AlreadyRunning;
        }

        var port = app.Services.GetRequiredService<WebHostOptions>().Port;
        try
        {
            await app.StartAsync(cancellationToken);
        }
        catch (Exception ex) when (IsAddressInUse(ex))
        {
            app.Logger.LogCritical(
                "Port {Port} is in use, so Tutti cannot start. Stop the program using it, or set Tutti:Web:Port to a free port.", port);
            return StartResult.PortInUse;
        }

        app.Logger.LogInformation("Tutti is running at http://localhost:{Port}/", port);
        return StartResult.Started;
    }

    /// <summary>
    /// Runs until a stop request, which shuts down gracefully (L2-041 AC2), and returns the exit code: 0 after a stop
    /// and for a second instance, which is not an error since the first one carries on; 1 when the port is in use.
    /// </summary>
    public static async Task<int> RunAsync(WebApplication app)
    {
        switch (await StartAsync(app))
        {
            case StartResult.AlreadyRunning: return 0;
            case StartResult.PortInUse: return 1;
        }
        await app.WaitForShutdownAsync();
        return 0;
    }

    public enum StartResult { Started, AlreadyRunning, PortInUse }

    private static bool IsAddressInUse(Exception ex) =>
        ex is AddressInUseException
        || ex is IOException { InnerException: AddressInUseException }
        || ex is SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse }
        || ex.InnerException is not null && IsAddressInUse(ex.InnerException);
}
