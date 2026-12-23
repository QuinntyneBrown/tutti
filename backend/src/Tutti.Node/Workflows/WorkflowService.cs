using System.Text.Json;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Node.Workflows;

/// <summary>Coordinates owner actions and scheduled runs on this node (L2-090, L2-092, L2-093).</summary>
public sealed class WorkflowService(WorkflowStore store, WorkflowSchedules schedules, WorkflowNotifications notifications, LocalLedger ledger,
    WorkflowTasks tasks, WorkSchedules work, LedgerStore jobsStore, CurrentFactory factory, TimeProvider time, ILogger<WorkflowService> logger)
{
    private readonly Lock _gate = new();
    private long _lastPauseCheck = -1;
    private bool _watchPauses = true;

    public WorkflowRun Start(WorkflowRequest request)
    {
        if (request.Id == Guid.Empty || request.Definition is null)
            throw new WorkflowException("A run ID and a workflow are required.");
        var plan = request.Definition.Plan();
        var definition = WorkflowParameters.Resolve(request.Definition, request.Values);
        var source = ReferenceEquals(definition, request.Definition) ? null : request.Definition;
        if (source is not null) plan = definition.Plan();
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            if (store.Get(request.Id) is { } existing)
            {
                if (JsonSerializer.Serialize(existing.Definition) != JsonSerializer.Serialize(definition) ||
                    JsonSerializer.Serialize(existing.Source) != JsonSerializer.Serialize(source))
                    throw new WorkflowException("This run ID was already used for another workflow.", conflict: true);
                return existing;
            }
            var loop = definition.Cards.FirstOrDefault(c => c.Loop is not null)?.Loop;
            var now = time.GetUtcNow();
            var schedule = loop is null ? null :
                new WorkflowSchedule(request.Id, definition.Title, request.Id, loop.Seconds, now.AddSeconds(loop.Seconds));
            Dispatch(member, request.Id, definition, now, plan, schedule, source: source);
            return store.Get(request.Id)!;
        }
    }

    public bool Stop(Guid id)
    {
        lock (_gate) return schedules.Stop(id);
    }

    public bool Decide(Guid id, int cardId, bool approve)
    {
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            return tasks.Decide(member, id, cardId, approve);
        }
    }

    public bool Continue(Guid id, int cardId)
    {
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            var run = store.Get(id);
            var pause = run?.Pauses?.SingleOrDefault(p => p.CardId == cardId);
            if (pause is null) return false;
            if (pause.Status == "Continued") return true;
            if (pause.Status != "Paused") throw new WorkflowException("This step is not paused.", conflict: true);
            Advance(member, run!, cardId);
            return true;
        }
    }

    public void Tick()
    {
        lock (_gate)
        {
            if (factory.Membership is not { } member) return;
            // Recheck on the first tick after restart and whenever jobs change, even on a peer.
            var version = jobsStore.Version;
            if (_watchPauses && _lastPauseCheck != version)
            {
                var complete = true;
                var waiting = store.Waiting();
                _watchPauses = waiting.Count != 0;
                foreach (var id in waiting)
                {
                    try
                    {
                        if (store.Get(id) is { } run) Advance(member, run);
                    }
                    catch (Exception ex)
                    {
                        complete = false;
                        logger.LogWarning(ex, "Could not check pauses for workflow {Id}", id);
                    }
                }
                if (complete) _lastPauseCheck = version;
            }
            tasks.Process(member);
            var now = time.GetUtcNow();
            foreach (var pending in work.Due(now))
            {
                try { Launch(member, pending, now); }
                catch (Exception ex) { logger.LogWarning(ex, "Could not launch schedule {Id}", pending.Id); }
            }
            foreach (var schedule in schedules.Active(now))
            {
                try { Repeat(member, schedule, now); }
                catch (Exception ex) { logger.LogWarning(ex, "Could not start a repeat of workflow {Id}", schedule.Id); }
            }
        }
    }

    private void Launch(FactoryMembership member, PendingWork pending, DateTimeOffset now)
    {
        var request = pending.Request;
        if (pending.LastId is Guid last && (request.Job != null
            ? jobsStore.GetJob(last)?.Status.IsActive() == true
            : store.Get(last)?.HasPendingWork == true))
        {
            work.Skip(pending, now);
            return;
        }

        var id = Guid.NewGuid();
        if (request.Job != null)
        {
            var draft = request.Draft() with { DedupKey = $"scheduled:{id:N}" };
            ledger.RecordBatch([new JobCreated { JobId = id, Draft = draft }], (connection, tx) =>
            {
                if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", true);
                pending.Advance(connection, tx, now, id);
            });
            return;
        }

        var definition = request.Resolve();
        Dispatch(member, id, definition, now, definition.Plan(), null,
            source: ReferenceEquals(definition, request.Definition) ? null : request.Definition, pending: pending);
    }

    private void Repeat(FactoryMembership member, WorkflowSchedule schedule, DateTimeOffset now)
    {
        var last = store.Get(schedule.LastRunId);
        if (last is null) return;
        var next = schedule.Advance(now);
        if (last.HasPendingWork)
        {
            schedules.Skip(next);
            return;
        }

        var original = last.Id == schedule.Id ? last : store.Get(schedule.Id)!;
        var loop = original.Definition.Cards.Single(c => c.Loop is not null);
        var selected = new HashSet<int> { loop.Id };
        var plan = original.Definition.Plan();
        // The plan visits each prerequisite before its consumers, so one pass finds the whole branch.
        foreach (var (card, _) in plan)
            if (loop.Loop!.Scope == "workflow" || (loop.Loop.Scope == "branch" && card.After.Any(selected.Contains)))
                selected.Add(card.Id);

        var definition = original.Definition with
        {
            Cards = original.Definition.Cards.Where(c => selected.Contains(c.Id))
                .Select(c => c with { After = c.After.Where(selected.Contains).ToArray() }).ToArray(),
        };
        var id = Guid.NewGuid();
        Dispatch(member, id, definition, now, plan, next with { LastRunId = id }, original);
    }

    private void Dispatch(FactoryMembership member, Guid id, WorkflowDefinition definition, DateTimeOffset now,
        IReadOnlyList<WorkflowStep> plan, WorkflowSchedule? schedule, WorkflowRun? original = null,
        WorkflowDefinition? source = null, PendingWork? pending = null)
    {
        var selected = definition.Cards.Select(c => c.Id).ToHashSet();
        var jobs = plan.Where(s => s.Draft is not null && selected.Contains(s.Card.Id))
            .Select(s => new WorkflowJob(s.Card.Id, Guid.NewGuid(), "Blocked", Deferred: true)).ToArray();
        var pauses = definition.Cards.Where(c => c.Kind == "pause")
            .Select(c => new WorkflowPause(c.Id, "Blocked", c.EmailWhenPaused == true ? "Pending" : "Off")).ToArray();
        var run = new WorkflowRun(id, definition, now, jobs, schedule, Source: source,
            Pauses: pauses.Length == 0 ? null : pauses);
        Advance(member, run, initial: plan, original: original, pending: pending);
    }

    private void Advance(FactoryMembership member, WorkflowRun run, int? continued = null,
        IReadOnlyList<WorkflowStep>? initial = null, WorkflowRun? original = null, PendingWork? pending = null)
    {
        if (run.Schedule is { } loop && loop.Id != run.Id) original ??= store.Get(loop.Id);
        var plan = initial ?? (original ?? run).Definition.Plan();
        var (updated, events) = WorkflowProgress.Advance(run, plan, original, continued);
        if (initial is null && updated.Jobs.SequenceEqual(run.Jobs) && updated.Pauses!.SequenceEqual(run.Pauses!)) return;

        ledger.RecordBatch(events, (connection, tx) =>
        {
            if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
            store.Save(connection, tx, updated, create: initial is not null);
            WorkflowTaskStore.Register(connection, tx, updated, events.Select(e => e.JobId).ToHashSet());
            pending?.Advance(connection, tx, run.CreatedAt, run.Id);
            if (initial is not null && run.Schedule is { } schedule) WorkflowSchedules.Save(connection, tx, schedule);
        });
        if (updated.Pauses is not null)
        {
            _watchPauses = true;
            if (updated.Pauses.Any(p => p.Status == "Paused" && p.Email == "Pending")) notifications.Wake();
        }
    }
}
