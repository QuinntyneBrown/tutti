using System.Text.Json;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Node.Workflows;

/// <summary>
/// Who starts a run, if not the owner: <see cref="Known"/> gives the run an earlier request already started, and
/// <see cref="Save"/> records the origin in the transaction that creates the run.
/// </summary>
public sealed record WorkflowOrigin(Func<WorkflowRun?> Known, Action<Microsoft.Data.Sqlite.SqliteConnection, Microsoft.Data.Sqlite.SqliteTransaction, Guid> Save);

/// <summary>Coordinates owner actions and scheduled runs on this node (L2-090, L2-092, L2-093).</summary>
public sealed partial class WorkflowService(WorkflowStore store, WorkflowSchedules schedules, WorkflowNotifications notifications, LocalLedger ledger,
    WorkflowTemplates templates, WorkflowTasks tasks, PauseDecisions decisions, WorkSchedules work, LedgerStore jobsStore, WorkflowBudgets budgets, Interventions interventions, WorkflowChaining chaining, CurrentFactory factory, TimeProvider time, WorkflowReports reports, WorkflowRestarts restarts, ILogger<WorkflowService> logger)
{
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _wake = new(0, 1);
    private int _wakePending;
    private long _lastProgressCheck = -1;
    private bool _watchProgress = true;
    private bool _progressDirty = true;
    private long _budgetVersion = -1;
    private DateTimeOffset _budgetsChecked;

    public void Wake()
    {
        // Ledger callbacks may run during a tick. Consume the flag only under the scheduler lock.
        if (Interlocked.Exchange(ref _wakePending, 1) == 0 && _wake.CurrentCount == 0) _wake.Release();
    }

    internal Task WaitAsync(CancellationToken ct) => _wake.WaitAsync(ct);

    /// <param name="origin">Set when a client program starts the run (L2-285), not the owner.</param>
    public WorkflowRun Start(WorkflowRequest request, WorkflowOrigin? origin = null) => StartCore(request, origin, null);

    // L2-287 AC8. A prompt can identify a missing choice, never authorize sharing.
    private static void CheckFileSelections(WorkflowDefinition definition)
    {
        foreach (var card in definition.Cards)
        {
            if (card.Workflow is { } child) CheckFileSelections(child);
            if (card.Kind is null && card.After.Length > 0 && card.FilesFrom is null &&
                System.Text.RegularExpressions.Regex.IsMatch(card.Prompt, @"\$(?:TUTTI_INPUT_DIR\b|\{TUTTI_INPUT_DIR\})"))
                throw new WorkflowException($"Step {card.Id} uses TUTTI_INPUT_DIR. Select Pass its files on each required connection (filesFrom), or specify filesFrom: [] for checkpoints only.");
        }
    }

    // A replay already has the resolved inputs and the original saved definition.
    private WorkflowRun StartCore(WorkflowRequest request, WorkflowOrigin? origin, WorkflowRun? replay)
    {
        if (request.Id == Guid.Empty || request.Definition is null)
            throw new WorkflowException("A run ID and a workflow are required.");
        var plan = request.Definition.Plan();
        var definition = replay?.Definition ?? WorkflowParameters.Resolve(request.Definition, request.Values).WithEvaluation();
        var source = replay != null ? replay.Source : ReferenceEquals(definition, request.Definition) ? null : request.Definition;
        if (source is not null) plan = definition.Plan();
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            if (origin?.Known() is { } known) return known;
            var depJobs = (request.DependsOn ?? []).Distinct().ToArray();
            var depWorkflows = (request.DependsOnWorkflows ?? []).Distinct().ToArray();
            if (store.Get(request.Id) is { } existing)
            {
                if (!WorkflowSignIns.Identical(existing.Definition, definition) ||
                    JsonSerializer.Serialize(existing.Source) != JsonSerializer.Serialize(source) ||
                    !(existing.DependsOn ?? []).SequenceEqual(depJobs) ||
                    !(existing.DependsOnWorkflows ?? []).SequenceEqual(depWorkflows))
                    throw new WorkflowException("This run ID was already used for another workflow.", conflict: true);
                return existing;
            }
            CheckFileSelections(definition);
            chaining.ValidateWorkflowWaits(request, definition);
            // L2-289 AC3: only a saved workflow can use a sign-in, and its jobs say which one that is.
            if (replay == null)
                definition = WorkflowSignIns.Mark(definition, WorkflowSignIns.Asks(request.Definition) ? templates.Find(request.Definition) : null);
            plan = definition.Plan();
            // L2-269 AC2: starting a failed workflow again is the owner's work on the earlier run.
            if (origin is null && interventions.FailedRunOf(definition) is { } failed && store.Get(failed)?.Status is "Failed" or "Cancelled")
                interventions.Record(InterventionKinds.Restart, runId: failed);
            var loop = definition.Cards.FirstOrDefault(c => c.Loop is not null)?.Loop;
            var now = time.GetUtcNow();
            var schedule = loop is null ? null :
                new WorkflowSchedule(request.Id, definition.Title, request.Id, loop.Seconds, now.AddSeconds(loop.Seconds));
            if (depJobs.Length > 0 || depWorkflows.Length > 0)
            {
                if (chaining.TryImmediateWorkflowIncoming(depJobs, depWorkflows, definition.LocalOnly, out var incoming))
                {
                    Dispatch(member, request.Id, definition, now, plan, schedule, source: source, origin: origin,
                        template: request.TemplateId, depJobs: depJobs, depWorkflows: depWorkflows, waitState: "Released",
                        incoming: incoming.Length == 0 ? null : incoming);
                }
                else
                {
                    var blockedRun = WorkflowProgress.Initial(request.Id, definition, now, plan, schedule, source) with
                    {
                        TemplateId = request.TemplateId,
                        DependsOn = depJobs.Length == 0 ? null : depJobs,
                        DependsOnWorkflows = depWorkflows.Length == 0 ? null : depWorkflows,
                        WaitState = "Waiting",
                    };
                    ledger.RecordBatch([], (connection, tx) =>
                    {
                        if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
                        store.Save(connection, tx, blockedRun, create: true);
                        WorkflowChaining.SaveWorkflowWaits(connection, tx, request.Id, depJobs, depWorkflows);
                        origin?.Save(connection, tx, request.Id);
                        if (schedule is not null) WorkflowSchedules.Save(connection, tx, schedule);
                    });
                    reports.Start(request.Id);
                    Wake();
                }
                return store.Get(request.Id)!;
            }
            Dispatch(member, request.Id, definition, now, plan, schedule, source: source, origin: origin, template: request.TemplateId);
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
            var decided = tasks.Decide(member, id, cardId, approve);
            if (decided)
            {
                if (approve) interventions.Record(InterventionKinds.Review, runId: id, cardId: cardId);
                _progressDirty = true;
                _watchProgress = true;
            }
            return decided;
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
            if (run!.Definition.Cards.Single(c => c.Id == cardId).Decision is not null)
                throw new WorkflowException("This pause needs a decision.", conflict: true);
            Advance(member, run, cardId);
            Decided(member, run, cardId);
            return true;
        }
    }

    private void Decided(FactoryMembership member, WorkflowRun run, int cardId)
    {
        interventions.Record(InterventionKinds.DrawnPause, runId: run.Id, cardId: cardId);
        _progressDirty = true;
        _watchProgress = true;
        if (run.ParentRunId is Guid parentId) AdvanceAncestors(member, parentId);
        chaining.Evaluate(member);
    }

    /// <summary>
    /// Carries out the owner's decision at a pause (L2-286): goes on with the answers, sends the work back to an earlier
    /// step, or stops the branch. The first decision on a round counts. False when there is no such pause.
    /// </summary>
    public bool Decide(Guid id, int cardId, DecisionRequest request)
    {
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            var run = store.Get(id);
            if (run?.Pauses?.SingleOrDefault(p => p.CardId == cardId) is not { } pause) return false;
            var card = run.Definition.Cards.Single(c => c.Id == cardId);
            if (card.Decision is null) throw new WorkflowException("This pause only needs Continue.", conflict: true);
            var made = pause.Decisions ?? [];
            if (request.Round >= 0 && request.Round < made.Length)
                return made[request.Round].Decision is PauseDecision.Approved or PauseDecision.Answered == request.Approve ? true
                    : throw new WorkflowException("This was already decided.", conflict: true);
            if (pause.Status != "Paused" || request.Round != made.Length) throw new WorkflowException("This step is not paused.", conflict: true);
            var decision = decisions.Check(run, card, request, time.GetUtcNow());
            var next = decision.Decision == PauseDecision.SentBack ? SendBack(run, card) : run;
            next = next with
            {
                Pauses = [.. next.Pauses!.Select(p => p.CardId != cardId ? p : p with
                {
                    Decisions = [.. made, decision], Status = decision.Decision switch { PauseDecision.SentBack => "Blocked", PauseDecision.Declined => "Cancelled", _ => p.Status },
                })],
            };
            Advance(member, next, continued: request.Approve ? cardId : null, was: run);
            Decided(member, run, cardId);
            return true;
        }
    }

    /// <summary>Puts new jobs in place of the chosen step's and of every step between it and the pause.</summary>
    private WorkflowRun SendBack(WorkflowRun run, WorkflowCard pause)
    {
        var target = pause.Decision!.BackTo!.Value;
        var again = PauseDecisions.Before(run.Definition, pause.Id).Where(id => id == target || PauseDecisions.Before(run.Definition, id).Contains(target)).ToHashSet();
        var titles = run.Definition.Cards.ToDictionary(c => c.Id, c => c.Title);
        var replaced = run.Jobs.Where(j => again.Contains(j.CardId)).Select(j =>
            new WorkflowReplacement(j.CardId, jobsStore.GetJob(j.JobId)?.Draft.Title ?? titles[j.CardId], j.JobId, Guid.NewGuid(), SentBack: true)).ToArray();
        var ids = replaced.ToDictionary(r => r.CardId, r => r.JobId);
        return run with
        {
            Jobs = [.. run.Jobs.Select(j => ids.TryGetValue(j.CardId, out var id) ? new WorkflowJob(j.CardId, id, "Blocked", Deferred: true) : j)],
            Pauses = [.. run.Pauses!.Select(p => again.Contains(p.CardId) ? p with { Status = "Blocked" } : p)],
            SubRuns = run.SubRuns?.Select(s => again.Contains(s.CardId) ? new WorkflowSubRun(s.CardId, Guid.NewGuid(), "Blocked", Deferred: true, Title: titles[s.CardId]) : s).ToArray(),
            TaskLists = run.TaskLists?.Where(b => replaced.All(r => r.Was != b.ParentId)).ToArray(),
            Resumes = [.. run.Resumes ?? [], new(time.GetUtcNow(), replaced)],
        };
    }

    public ResumePlan? PlanResume(Guid id) => store.Get(id) is { } run ? new WorkflowRecovery(store, jobsStore).Plan(run) : null;

    /// <summary>
    /// Runs failed steps of a run again, and every step that was cancelled because of them (L2-275). Asking again for a
    /// step that was already replaced changes nothing.
    /// </summary>
    public WorkflowRun? Resume(Guid id, ResumeRequest request)
    {
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            if (store.Get(id) is not { } run) return null;
            if (restarts.Latest(budgets.Outermost(id)!.Id) is { Pending: true })
                throw new WorkflowException("Cancel the pending restart before resuming a step.", conflict: true);
            var recovery = new WorkflowRecovery(store, jobsStore);
            var steps = recovery.Plan(run).Steps;
            var chosen = new Dictionary<Guid, string?>();
            if (request.Steps is null) foreach (var step in steps.Where(s => s.State == "failed")) chosen[step.JobId] = null;
            foreach (var choice in request.Steps ?? [])
            {
                if (choice is null || choice.Prompt is { } prompt && (string.IsNullOrWhiteSpace(prompt) || prompt.Length > Jobs.JobDraftParser.MaxPrompt))
                    throw new WorkflowException("Enter a prompt of up to 65,536 characters.");
                if (steps.Any(s => s.JobId == choice.JobId)) chosen[choice.JobId] = choice.Prompt;
                else if (jobsStore.GetJob(choice.JobId) is null) throw new WorkflowException("This step is not part of the run.");
            }
            if (chosen.Count == 0) return run;

            // A nested run holds up the runs around it, so the change starts at the top.
            var top = run;
            for (var depth = 0; depth <= WorkflowDefinition.MaxDepth && top.ParentRunId is { } parent && store.Get(parent) is { } outer; depth++) top = outer;
            var now = time.GetUtcNow();
            // A repeat takes its steps from the first run, so an edited prompt goes there too and the next repeat has it.
            var original = top.Schedule is { } loop && loop.Id != top.Id ? store.Get(loop.Id) : null;
            var changes = recovery.Apply(top, chosen, now, (next, plan, incoming) =>
            {
                if (original is null || next.Id != top.Id)
                    return WorkflowProgress.Advance(next, plan, null, now, store.TerminalJobs, jobsStore.GetJob, incoming: incoming);
                var prompts = next.Definition.Cards.ToDictionary(c => c.Id, c => c.Prompt);
                original = original with
                {
                    Definition = original.Definition with
                    {
                        Cards = [.. original.Definition.Cards.Select(c => prompts.TryGetValue(c.Id, out var prompt) ? c with { Prompt = prompt } : c)],
                    },
                };
                return WorkflowProgress.Advance(next, original.Definition.Plan(), original, now, store.TerminalJobs, jobsStore.GetJob, incoming: incoming);
            });
            var events = changes.SelectMany(c => c.Events).ToList();
            var superseded = changes.SelectMany(c => c.Superseded).ToList();
            var emitted = events.Select(e => e.JobId).ToHashSet();
            ledger.RecordBatch([.. budgets.Hold(top.Id, events), .. superseded], (connection, tx) =>
            {
                if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
                ClientRuns.Reopen(connection, tx, top.Id);
                foreach (var change in changes)
                {
                    foreach (var parent in change.DroppedGenerators) WorkflowTaskStore.Drop(connection, tx, parent);
                    store.Save(connection, tx, change.Run, create: false);
                    if (change.Run.Resumes is not null) WorkflowStore.SaveResumes(connection, tx, change.Run);
                    if (change.Run.Id == top.Id && original is not null) WorkflowStore.SaveResumes(connection, tx, original);
                    foreach (var (batch, tasks) in change.Batches) WorkflowTaskStore.Transition(connection, tx, batch, batch.State, tasks);
                    WorkflowTaskStore.Register(connection, tx, change.Run, emitted);
                    foreach (var child in change.Created)
                    {
                        store.Save(connection, tx, child, create: true);
                        WorkflowTaskStore.Register(connection, tx, child, emitted);
                    }
                }
            });
            interventions.Record(InterventionKinds.Resume, runId: id);
            _watchProgress = _progressDirty = true;
            notifications.Wake();
            return store.Get(id);
        }
    }

    /// <summary>Reads the runs with limits only when jobs changed, or now and then because time passes.</summary>
    private void CheckBudgets()
    {
        var (now, version) = (time.GetUtcNow(), jobsStore.Version);
        if (version == _budgetVersion && now - _budgetsChecked < TimeSpan.FromSeconds(10)) return;
        try
        {
            budgets.Apply();
            (_budgetVersion, _budgetsChecked) = (jobsStore.Version, now);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Could not check the limits of workflow runs"); }
    }

    /// <summary>Changes the limits of an unfinished run, which goes on at once if none is reached any more (L2-282).</summary>
    public BudgetState? Limit(Guid id, LimitPolicy limits)
    {
        limits.Validate();
        lock (_gate)
        {
            if (budgets.Outermost(id) is not { } run) return null;
            if (!run.HasPendingWork) throw new WorkflowException("This run is over.", conflict: true);
            var policy = (run.Definition.Unattended ?? new()) with { Limits = limits == new LimitPolicy() ? null : limits };
            var next = run with { Definition = run.Definition with { Unattended = policy == new WorkflowPolicy() ? null : policy } };
            ledger.RecordBatch([], (connection, tx) =>
            {
                store.Save(connection, tx, next, create: false);
                WorkflowStore.SaveResumes(connection, tx, next);
            });
            if (budgets.Of(run).Reached.Length > 0) interventions.Record(InterventionKinds.Limit, runId: run.Id);
            budgets.Apply(next);
            return budgets.Of(next);
        }
    }

    /// <summary>Ends a run: cancels its jobs, and what waits in it (L2-282, L2-325).</summary>
    public bool StopRun(Guid id)
    {
        lock (_gate)
        {
            var member = factory.Membership ?? throw new WorkflowException("Join a factory first.", conflict: true);
            if (budgets.Outermost(id) is not { } run) return false;
            if (run.Schedule is { } loop) schedules.Stop(loop.Id);
            var tree = budgets.Tree(run).ToList();
            var stopping = tree.SelectMany(r => r.JobIds).Select(jobsStore.GetJob).OfType<JobState>()
                .Where(j => j.Status.IsActive() && !j.CancelRequested).GroupBy(j => j.Draft.LocalOnly);
            foreach (var scope in stopping) ledger.RecordBatch([.. scope.Select(j => new JobCancelRequested { JobId = j.JobId })], null);
            ledger.RecordBatch([], (connection, tx) =>
            {
                if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
                foreach (var r in tree)
                {
                    store.Save(connection, tx, r with
                    {
                        WaitState = r.WaitState == "Waiting" ? "Cancelled" : r.WaitState,
                        WaitReason = r.WaitState == "Waiting" ? (r.WaitReason ?? "cancelled") : r.WaitReason,
                        Jobs = [.. r.Jobs.Select(j => j.Deferred ? j with { Status = "Cancelled" } :
                            j.Status == WorkflowStore.Repairing ? j with { Repair = true } : j)],
                        Pauses = r.Pauses?.Select(p => p.Status is "Blocked" or "Paused" ? p with { Status = "Cancelled" } : p).ToArray(),
                        SubRuns = r.SubRuns?.Select(s => s.Deferred ? s with { Status = "Cancelled" } : s).ToArray(),
                    }, create: false);
                    foreach (var batch in tasks.Open(r.Id))
                        WorkflowTaskStore.Transition(connection, tx, batch, "Cancelled", [.. batch.Tasks.Where(t => t.JobId is not null).Select(t => t with { Status = null })]);
                }
            });
            chaining.Evaluate(member);
            Wake();
            return true;
        }
    }

    public void Tick()
    {
        lock (_gate)
        {
            if (factory.Membership is not { } member) return;
            if (Interlocked.Exchange(ref _wakePending, 0) != 0) _watchProgress = _progressDirty = true;
            ProcessRestarts(member);
            CheckBudgets();
            tasks.Process(member);
            // Recheck on the first tick after restart, after local workflow decisions, and whenever jobs change.
            var version = jobsStore.Version;
            if (_watchProgress && (_progressDirty || _lastProgressCheck != version))
            {
                var complete = true;
                for (var pass = 0; pass <= WorkflowDefinition.MaxDepth + 1; pass++)
                {
                    var waiting = store.Waiting();
                    _watchProgress = waiting.Count != 0;
                    var progressed = false;
                    foreach (var id in waiting)
                    {
                        try
                        {
                            if (store.Get(id) is not { } run) continue;
                            if (Advance(member, run)) progressed = true;
                            else if (!run.HasPendingWork) store.Unwatch(id);
                        }
                        catch (Exception ex)
                        {
                            complete = false;
                            if (ex is WorkflowTaskStore.InvalidTasksException) reports.ReadFailed(id, ex);
                            else logger.LogWarning(ex, "Could not advance workflow {Id}", id);
                        }
                    }
                    if (!progressed && !chaining.Evaluate(member)) break;
                }
                chaining.Evaluate(member);
                if (complete)
                {
                    // The version from before the look: a job that ended during it is looked at on the next tick.
                    _lastProgressCheck = version;
                    _progressDirty = false;
                }
            }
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

    private void AdvanceAncestors(FactoryMembership member, Guid parentId)
    {
        var current = (Guid?)parentId;
        for (var depth = 0; depth <= WorkflowDefinition.MaxDepth && current is Guid id; depth++)
        {
            if (store.Get(id) is not { } run) break;
            if (!Advance(member, run)) break;
            current = run.ParentRunId;
        }
    }

    private void Launch(FactoryMembership member, PendingWork pending, DateTimeOffset now)
    {
        var request = pending.Request;
        var isJob = request.Job is not null || request.JobTemplate is not null;
        if (pending.LastId is Guid last && (isJob
            ? jobsStore.GetJob(last)?.Status.IsActive() == true
            : store.Get(last)?.HasPendingWork == true))
        {
            work.Skip(pending, now);
            return;
        }

        var id = Guid.NewGuid();
        if (isJob)
        {
            var draft = (request.JobTemplate is not null ? request.ResolveJob() : request.Draft()) with { DedupKey = $"scheduled:{id:N}" };
            ledger.RecordBatch([new JobCreated { JobId = id, Draft = draft }], (connection, tx) =>
            {
                if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", true);
                pending.Advance(connection, tx, now, id);
            });
            return;
        }

        var definition = request.Resolve().WithEvaluation();
        Dispatch(member, id, definition, now, definition.Plan(), null,
            source: ReferenceEquals(definition, request.Definition) ? null : request.Definition, pending: pending, template: request.TemplateId);
    }

    internal static WorkflowDefinition RepeatDefinition(WorkflowRun original)
    {
        var loop = original.Definition.Cards.Single(c => c.Loop is not null);
        var selected = new HashSet<int> { loop.Id };
        var plan = original.Definition.Plan();
        // The plan visits each prerequisite before its consumers, so one pass finds the whole branch.
        foreach (var (card, _) in plan)
            if (loop.Loop!.Scope == "workflow" || (loop.Loop.Scope == "branch" && card.After.Any(selected.Contains)))
                selected.Add(card.Id);

        return original.Definition with
        {
            Cards = original.Definition.Cards.Where(c => selected.Contains(c.Id))
                .Select(c => c with
                {
                    After = c.After.Where(selected.Contains).ToArray(),
                    FilesFrom = c.FilesFrom?.Where(selected.Contains).ToArray(),
                    // The step to send work back to is outside this branch, so declining stops it (L2-286).
                    Decision = c.Decision is { BackTo: { } back } asks && !selected.Contains(back) ? asks with { BackTo = null, Rounds = null } : c.Decision,
                }).ToArray(),
        };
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
        var definition = RepeatDefinition(original);
        var plan = original.Definition.Plan();
        var id = Guid.NewGuid();
        Dispatch(member, id, definition, now, plan, next with { LastRunId = id }, original, template: original.TemplateId);
    }

    private void Dispatch(FactoryMembership member, Guid id, WorkflowDefinition definition, DateTimeOffset now,
        IReadOnlyList<WorkflowStep> plan, WorkflowSchedule? schedule, WorkflowRun? original = null,
        WorkflowDefinition? source = null, PendingWork? pending = null, WorkflowOrigin? origin = null, Guid? template = null,
        Guid[]? depJobs = null, Guid[]? depWorkflows = null, string? waitState = null, Guid[]? incoming = null)
    {
        var run = WorkflowProgress.Initial(id, definition, now, plan, schedule, source) with
        {
            TemplateId = template,
            DependsOn = depJobs is { Length: > 0 } ? depJobs : null,
            DependsOnWorkflows = depWorkflows is { Length: > 0 } ? depWorkflows : null,
            WaitState = waitState,
        };
        Advance(member, run, initial: plan, original: original, pending: pending, origin: origin, incoming: incoming);
        reports.Start(id);
    }

    private bool Advance(FactoryMembership member, WorkflowRun run, int? continued = null,
        IReadOnlyList<WorkflowStep>? initial = null, WorkflowRun? original = null, PendingWork? pending = null,
        WorkflowOrigin? origin = null, WorkflowRun? was = null, Guid[]? incoming = null)
    {
        // What is saved now; run already holds a decision (L2-286).
        var saved = was ?? run;
        if (run.Schedule is { } loop && loop.Id != run.Id) original ??= store.Get(loop.Id);
        var plan = initial ?? (original ?? run).Definition.Plan();
        if (run.WaitState == "Waiting") return false;
        var (updated, events, createdRuns) = WorkflowProgress.Advance(
            run, plan, original, time.GetUtcNow(), store.TerminalJobs, jobsStore.GetJob, continued, incoming: incoming);
        var subDrift = initial is null && store.SubRunStatusDrifted(run.Id, updated.SubRuns);
        if (initial is null && !subDrift && createdRuns.Count == 0 && events.Count == 0 &&
            updated.Jobs.SequenceEqual(saved.Jobs) &&
            (updated.Pauses ?? []).SequenceEqual(saved.Pauses ?? []) &&
            (updated.SubRuns ?? []).SequenceEqual(saved.SubRuns ?? []))
            return false;

        var replaced = (updated.Resumes ?? []).Skip(saved.Resumes?.Length ?? 0).SelectMany(r => r.Steps).ToArray();
        if (was is not null)
        {
            var before = replaced.ToDictionary(r => r.JobId, r => r.Was);
            events = [.. events.Select(e => before.TryGetValue(e.JobId, out var old) ? e with { RetryOf = old } : e)];
        }
        var emitted = events.Select(e => e.JobId).ToHashSet();
        ledger.RecordBatch(budgets.Hold(run.Id, events), (connection, tx) =>
        {
            if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
            store.Save(connection, tx, updated, create: initial is not null);
            if (initial is not null && (updated.DependsOn is { Length: > 0 } || updated.DependsOnWorkflows is { Length: > 0 }))
                WorkflowChaining.SaveWorkflowWaits(connection, tx, updated.Id, updated.DependsOn ?? [], updated.DependsOnWorkflows ?? []);
            if (replaced.Length > 0)
            {
                WorkflowStore.SaveResumes(connection, tx, updated);
                foreach (var repaired in replaced) WorkflowTaskStore.Drop(connection, tx, repaired.Was);
            }
            WorkflowTaskStore.Register(connection, tx, updated, emitted);
            foreach (var child in createdRuns)
            {
                store.Save(connection, tx, child, create: true);
                WorkflowTaskStore.Register(connection, tx, child, emitted);
            }
            pending?.Advance(connection, tx, run.CreatedAt, run.Id);
            origin?.Save(connection, tx, run.Id);
            if (initial is not null && run.Schedule is { } schedule) WorkflowSchedules.Save(connection, tx, schedule);
        });
        if (updated.Pauses is not null || updated.SubRuns is not null || createdRuns.Count > 0 || updated.Watched)
        {
            _watchProgress = true;
            _progressDirty = true;
            if (new[] { updated }.Concat(createdRuns).Any(r => r.Pauses?.Any(p => p.Status == "Paused" && p.Email == "Pending") == true))
                notifications.Wake();
        }
        return true;
    }
}
