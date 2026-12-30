using Tutti.Node.Agents;
using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Scheduling;
using Tutti.Node.Security;
using Tutti.Node.Settings;
using Tutti.Node.Storage;
using Tutti.Node.Worker;

namespace Tutti.Node.Api;

// Store only locally generated codes and counters. No peer-provided strings enter the export.
public sealed class RecoveryHistory
{
    private readonly Queue<(DateTimeOffset At, string Code, int Count, Guid? Node, Guid? Job, string? Version)> _items = new();
    private readonly TimeProvider _time;
    private DateTimeOffset _last;
    public RecoveryHistory(TimeProvider time, CurrentFactory factory, LedgerStore ledger)
    {
        _time = time;
        ledger.JobChanged += job =>
        {
            var phase = job.Status == JobStatus.Running ? job.StartedAt == null ? "claimed" : "started" : job.Status.ToString().ToLowerInvariant();
            Record("job-" + phase, job.AttemptCount, job.Node, job.JobId);
        };
        factory.Changed += _ => { lock (_items) { _items.Clear(); _last = default; } };
    }

    internal void Record(string code, int count = 0, Guid? node = null, Guid? job = null, string? version = null)
    {
        lock (_items)
        {
            if (job.HasValue && _items.LastOrDefault() is var last && last.Job == job && last.Code == code && last.Count == count && last.Node == node) return;
            // Only numeric version components are safe to include from a remote announcement.
            var safeVersion = Version.TryParse(version, out var parsed) ? parsed.ToString() : null;
            _items.Enqueue((_time.GetUtcNow(), code, count, node, job, safeVersion));
            while (_items.Count > 128) _items.Dequeue();
        }
    }

    public bool Begin()
    {
        lock (_items)
        {
            if (_time.GetUtcNow() - _last < TimeSpan.FromSeconds(10)) return false;
            _last = _time.GetUtcNow();
            return true;
        }
    }

    public object Export()
    {
        lock (_items)
        {
            var now = _time.GetUtcNow();
            while (_items.TryPeek(out var first) && now - first.At > TimeSpan.FromHours(24)) _items.Dequeue();
            var jobs = _items.Select(x => x.Job).Distinct().ToList();
            var aliases = _items.Select(x => x.Node).Distinct().ToList();
            return new
            {
                version = HealthReport.Version,
                events = _items.Select(x => new
                {
                    secondsAgo = Math.Max(0, (long)(now - x.At).TotalSeconds),
                    x.Version,
                    x.Code,
                    x.Count,
                    job = x.Job is null ? null : $"job-{jobs.IndexOf(x.Job)}",
                    node = x.Node is null ? "local" : $"peer-{aliases.IndexOf(x.Node)}"
                }).ToArray()
            };
        }
    }
}

public sealed record WorkerView(Guid Id, string Name, bool Local, string Status, bool Accepting, int Free,
    IReadOnlyList<string> Capabilities, DateTimeOffset Seen, object? Path, bool Unreachable, bool ClockSkew, string? Endpoint = null, bool Updating = false)
{
    public int Slots { get; init; }
    public string? Version => Local ? HealthReport.Version :
        Capabilities.FirstOrDefault(x => x.StartsWith("tutti:", StringComparison.Ordinal))?[6..];

    public string Reason(JobDraft? draft = null, Guid? createdBy = null)
    {
        if (draft?.TargetComputer is { } target && target.NodeId != Id) return "different-computer";
        if (draft?.LocalOnly == true && !Local) return "local-only";
        if (draft?.ExternalOnly == true && (createdBy is { } origin ? Id == origin : Local)) return "external-only";
        if (Status != "online") return Status;
        if (ClockSkew) return "clock-skew";
        if (Unreachable) return "unreachable";
        if (!Accepting) return "paused";
        if (draft != null && Eligibility.Missing(draft, Capabilities).Count > 0) return "missing-capability";
        if (!Capabilities.Any(c => c.StartsWith("agent:", StringComparison.Ordinal))) return "no-agent";
        if (Updating) return "update-waiting";
        return Free > 0 ? "ready" : "busy";
    }
}

public sealed class FactoryDiagnostics(CurrentFactory factory, CurrentNode node, PeerTable peers, NodeSettingsStore settings,
    NodeCapabilities capabilities, AgentRegistry agents, JobWorker worker, LedgerStore ledger, AntiEntropy sync,
    NetworkChangeMonitor network, MeshNetworkStatus mesh, RecoveryHistory history, AnnounceSignal announce, TimeProvider time, Updates.UpdateWatch updates)
{
    public WorkerView[] Computers() => Computers(peers.Snapshot());

    private WorkerView[] Computers(IReadOnlyList<Peer> snapshot)
    {
        var pref = settings.Current;
        return [
            new(node.Identity?.NodeId ?? Guid.Empty, pref.Name, true, "online", pref.Accepting,
                worker.FreeSlots, capabilities.All, time.GetUtcNow(), null, false, false, Updating: updates.Waiting is { RetryAt: null }) { Slots = worker.Slots },
            ..snapshot.Select(p => new WorkerView(p.NodeId, p.Name, false, p.Status.ToString().ToLowerInvariant(),
                p.Accepting, p.FreeSlots, p.Capabilities, p.LastSeen, peers.PathEvidence(p.NodeId),p.Unreachable,p.ClockSkew, $"{p.Address}:{p.Port}") { Slots = p.TotalSlots })
        ];
    }

    public object Preview(Workflows.WorkflowDefinition definition)
    {
        var allMachines = Computers();
        var localMachines = Computers([]);
        var remoteMachines = allMachines.Where(m => !m.Local).ToArray();
        var collected = new List<(int Id, string Title, int[] After, JobDraft Draft, bool LocalOnly, bool ExternalOnly)>();

        void Flatten(Workflows.WorkflowDefinition current, bool parentLocal, bool parentExternal, string? parentAgent, string? parentTier, string prefix, int[] inheritedAfter, ComputerTarget? parentTarget = null)
        {
            var effective = current.Effective(parentLocal, parentAgent, parentModelTier: parentTier, parentExternalOnly: parentExternal, parentTarget: parentTarget);
            foreach (var step in effective.Plan())
            {
                var after = step.Card.After.Length > 0 ? step.Card.After : inheritedAfter;
                var label = string.IsNullOrEmpty(prefix) ? step.Card.Title : $"{prefix} · {step.Card.Title}";
                if (step.Card.Kind == "workflow")
                {
                    Flatten(step.Card.Workflow!, effective.LocalOnly, effective.ExternalOnly, effective.RequiredAgent, effective.ModelTier, label, after, effective.TargetComputer);
                    continue;
                }
                if (step.Draft is null) continue;
                collected.Add((step.Card.Id, label, after, step.Draft, effective.LocalOnly, effective.ExternalOnly));
            }
        }

        Flatten(definition, definition.LocalOnly, definition.ExternalOnly, definition.RequiredAgent, definition.ModelTier, "", []);

        var cards = collected.Select(item =>
        {
            var machines = item.LocalOnly ? localMachines : item.ExternalOnly ? remoteMachines : allMachines;
            if (item.Draft.TargetComputer is { } target) machines = machines.Where(c => c.Id == target.NodeId).ToArray();
            var matrix = machines.Select(c => new
            {
                c.Id,
                c.Name,
                reason = c.Reason(item.Draft),
                missing = Eligibility.Missing(item.Draft, c.Capabilities)
            }).ToArray();
            return new
            {
                item.Id,
                item.Title,
                item.After,
                matrix,
                access = item.Draft.Repository is null ? "workspace-unverified" : "repository-unverified"
            };
        }).ToArray();
        // Match independent steps to free slots, moving earlier choices to fit specialized work.
        var assignments = allMachines.ToDictionary(m => m.Id, _ => new List<int>());
        bool Place(int index, HashSet<Guid> seen)
        {
            foreach (var option in cards[index].matrix.Where(x => x.reason == "ready"))
            {
                if (!seen.Add(option.Id)) continue;
                var jobs = assignments[option.Id];
                if (jobs.Count < allMachines.First(m => m.Id == option.Id).Free)
                {
                    jobs.Add(index);
                    return true;
                }
                for (int i = 0; i < jobs.Count; i++)
                    if (Place(jobs[i], seen)) { jobs[i] = index; return true; }
            }
            return false;
        }
        for (int i = 0; i < cards.Length; i++)
            if (cards[i].After.Length == 0) Place(i, []);
        var starting = assignments.Values.SelectMany(v => v).ToHashSet();
        return new
        {
            cards = cards.Select((c, i) => new { c.Id, c.Title, c.After, c.matrix, c.access, canStart = starting.Contains(i) }),
            now = starting.Count,
            dependent = cards.Count(c => c.After.Length > 0),
            eligibleLater = cards.Count(c => c.After.Length > 0 && c.matrix.Any(x => x.reason is "busy" or "ready"))
        };
    }

    public IResult Verify(VerificationRequest request, LocalLedger local)
    {
        if (factory.Membership is not { } member || request.Agent != "codex" || request.Nodes is not { Length: > 0 and <= 32 } ids
            || ids.Distinct().Count() != ids.Length) return Results.BadRequest();
        var known = Computers().ToDictionary(c => c.Id);
        if (ids.Any(id => !known.ContainsKey(id) || id == Guid.Empty)) return Results.BadRequest();
        if (ids.Any(id => !known[id].Capabilities.Contains($"verify:{id:N}")))
            return Results.Problem(statusCode: 409, title: "Update the selected computers before verifying them.");
        var checks = ids.Select(id => new { node = id, jobId = Guid.NewGuid(), agent = request.Agent }).ToArray();
        var events = checks.Select(c => new JobCreated
        {
            JobId = c.jobId,
            Draft = new JobDraft
            {
                Title = "Verify computer " + c.node.ToString("N")[..8],
                MaxAttempts = 1,
                TimeLimitSeconds = 120,
                DedupKey = $"verify:{c.jobId:N}",
                RequiredCapabilities = [$"verify:{c.node:N}", "agent:codex", "tool:node"],
                Prompt = "Offline fixture review. Do not access the network or publish. Inspect this JavaScript for correctness. Write .tutti-output with first line TUTTI_OK and a second line explaining the checks, or TUTTI_FAILED and a reason. " + Verification.Fixture,
            }
        }).ToArray();
        local.RecordBatch(events, (_, _) =>
        {
            if (factory.Membership != member) throw new Workflows.WorkflowException("Factory membership changed.", conflict: true);
        });
        foreach (var check in checks) history.Record("verification-queued", 1, check.node, check.jobId);
        return Results.Accepted(value: checks);
    }

    public object Snapshot(Guid? jobId = null)
    {
        var job = jobId is Guid id ? ledger.GetJob(id) : null;
        var computers = Computers(peers.DisplaySnapshot());
        return new
        {
            at = time.GetUtcNow(),
            version = HealthReport.Version,
            member = factory.Membership != null,
            affectedJob = job == null ? null : new { job.JobId, job.Draft.Title, job.Draft.DependsOn },
            discovery = computers.Any(c => !c.Local && c.Status == "online") ? "observed" : "unknown",
            lastSuccess = peers.Snapshot().Where(p => p.Status != PeerStatus.Incompatible).Select(p => (DateTimeOffset?)p.LastSeen).Max(),
            mode = mesh.Current.Mode,
            interfaces = mesh.Current.Interfaces.Select(i => i.Name),
            computers = computers.Select(c => new
            {
                c.Version,
                supportsCheck = c.Capabilities.Contains($"verify:{c.Id:N}"),
                c.Id,
                c.Name,
                c.Endpoint,
                c.Local,
                c.Status,
                c.Accepting,
                c.Free,
                c.Seen,
                c.Path,
                capabilities = c.Capabilities.Where(x => !x.StartsWith("verify:", StringComparison.Ordinal) && !x.StartsWith("tutti:", StringComparison.Ordinal)),
                c.ClockSkew,
                c.Unreachable,
                reason = job?.Status == JobStatus.Blocked ? "dependencies" : c.Reason(job?.Draft),
                missing = job == null ? [] : Eligibility.Missing(job.Draft, c.Capabilities)
            }),
            profiles = agents.Statuses.Select(a => new { a.Name, a.Version, a.Installed, a.Reason, a.CheckedAt, source = agents.Source(a), readiness = a.Installed ? a.Name == "codex" ? "ready" : "unknown" : a.Reason }),
            sync = sync.Pending(),
            localContiguous = ledger.Digest().FirstOrDefault(d => d.Origin == node.Identity?.NodeId).Sequence,
            peerReceipts = sync.PeerReceipts(),
            network.Attempts,
            network.NextAttempt,
            history = history.Export()
        };
    }

    public async Task<IResult> Check(bool repair, CancellationToken token)
    {
        if (!history.Begin()) return Results.StatusCode(429);
        history.Record("online-before", peers.Snapshot().Count(p => p.Status == PeerStatus.Online));
        history.Record(repair ? "repair" : "recheck");
        if (repair && factory.Membership != null && mesh.Current.Mode == MeshModes.Connected) network.Request();
        await agents.ProbeAllAsync(token);
        announce.Now();
        history.Record("probe-complete", agents.Capabilities.Count);
        foreach (var c in Computers()) history.Record(c.Reason(), c.Free, c.Id, version: c.Version);
        if (repair)
        {
            await Task.Delay(TimeSpan.FromSeconds(4), time, token);
            history.Record("online-after", peers.Snapshot().Count(p => p.Status == PeerStatus.Online));
        }
        return Results.Ok(Snapshot());
    }
}

public sealed record VerificationRequest(Guid[] Nodes, string Agent);

public static class DiagnosticsEndpoints
{
    public static RouteGroupBuilder MapDiagnostics(this RouteGroupBuilder api)
    {
        var owner = api.MapGroup("/diagnostics").RequireOwner();
        owner.MapGet("", (FactoryDiagnostics report, Guid? jobId) => Results.Ok(report.Snapshot(jobId)));
        owner.MapGet("/export", (RecoveryHistory history) => Results.Ok(history.Export()));
        owner.MapPost("/recheck", (FactoryDiagnostics report, CancellationToken ct) => report.Check(false, ct));
        owner.MapPost("/paths", (DirectChecks checks, CancellationToken ct) => checks.Check(ct));
        owner.MapPost("/repair", (FactoryDiagnostics report, CancellationToken ct) => report.Check(true, ct));
        owner.MapPost("/preview", (HttpContext context, FactoryDiagnostics report, Guid? workflow) =>
            WorkflowEndpoints.Read<Workflows.WorkflowDefinition>(context, body =>
            {
                try { return Results.Ok(report.Preview(Workflows.WorkflowSignIns.Mark(body, workflow))); }
                catch (Workflows.WorkflowException ex) { return Results.Problem(statusCode: 400, title: ex.Message); }
            }));
        owner.MapPost("/verify", (HttpContext context, FactoryDiagnostics report, LocalLedger local) =>
            WorkflowEndpoints.Read<VerificationRequest>(context, body =>
            {
                try { return report.Verify(body, local); }
                catch (Workflows.WorkflowException) { return Results.Conflict(); }
            }));
        return api;
    }
}
