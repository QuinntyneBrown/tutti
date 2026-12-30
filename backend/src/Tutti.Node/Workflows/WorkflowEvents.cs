using Microsoft.Data.Sqlite;
using Tutti.Node.Ledger;
using Tutti.Node.Scheduling;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>
/// Something in a run that its owner wants to hear about (L2-281). <see cref="Kind"/> is <c>finished</c>, <c>failed</c>,
/// <c>review</c>, <c>stalled</c>, <c>limit-near</c> or <c>limit</c>. <see cref="Key"/> tells two events of a kind apart, so each is recorded once.
/// </summary>
internal sealed record WorkflowEvent(string Kind, string Key, string? Step = null, string? Cause = null, string? Action = null);

/// <summary>One email about a run: what happened, and how far the run is.</summary>
internal sealed record RunEmail(Guid RunId, string Title, long[] Ids, WorkflowEvent[] Events, int Succeeded, int Failed, int Skipped, TimeSpan Elapsed);

/// <summary>Finds the events of the runs that report them, and holds their emails until they are sent.</summary>
public sealed class WorkflowEvents(NodeDatabase database, WorkflowStore store, WorkflowTaskStore tasks, LedgerStore jobs, WorkflowScores scores, WorkflowBudgets budgets,
    UnrunnableJobs unrunnable, WorkflowNotifications notifications, TimeProvider time)
{
    /// <summary>What happens within this time goes into one email.</summary>
    internal static readonly TimeSpan Together = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Recheck = TimeSpan.FromSeconds(30);
    private long _version = -1;
    private DateTimeOffset _checked;

    /// <summary>Called on every look at the workflows. Reads runs only when jobs changed, or now and then for what depends on time.</summary>
    internal void Tick()
    {
        var now = time.GetUtcNow();
        var version = jobs.Version;
        if (version != _version || now - _checked >= Recheck)
        {
            foreach (var id in Ids("SELECT id FROM workflow_runs WHERE reported = 1;"))
                if (store.Get(id) is { } run) Check(run, now);
            (_version, _checked) = (version, now);
        }
        if (Due(now) is not null) notifications.Wake();
    }

    private void Check(WorkflowRun run, DateTimeOffset now)
    {
        var found = Find(run, now).ToList();
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        foreach (var e in found)
            Run(connection, tx, """
                INSERT INTO workflow_events (run_id, kind, key, at, step, cause, action, email)
                VALUES ($run, $kind, $key, $at, $step, $cause, $action, 'Pending') ON CONFLICT DO NOTHING;
                """, ("$run", run.Id.ToString()), ("$kind", e.Kind), ("$key", e.Key), ("$at", now.ToUnixTimeMilliseconds()),
                ("$step", e.Step), ("$cause", e.Cause), ("$action", e.Action));
        // What was settled before its email went out needs none.
        Run(connection, tx, """
            UPDATE workflow_events SET email = 'Off' WHERE run_id = $run AND email IN ('Pending', 'Missing', 'Failed') AND kind <> 'finished'
              AND kind || ' ' || key NOT IN (SELECT value FROM json_each($found));
            """, ("$run", run.Id.ToString()), ("$found", System.Text.Json.JsonSerializer.Serialize(found.Select(e => e.Kind + " " + e.Key))));
        if (!run.HasPendingWork) Run(connection, tx, "UPDATE workflow_runs SET reported = 0 WHERE id = $run;", ("$run", run.Id.ToString()));
        tx.Commit();
    }

    private IEnumerable<WorkflowEvent> Find(WorkflowRun run, DateTimeOffset now)
    {
        if (run.WaitState == "Waiting" || run.Definition.Unattended?.Email is not { Any: true } wanted) yield break;
        var budget = run is { HasPendingWork: true, Definition.Unattended.Limits: not null } ? budgets.Of(run) : null;
        // The limit is part of the key: a raised one is announced again. L2-282.
        foreach (var name in budget?.Near ?? [])
            yield return new("limit-near", $"{name} {Limit(budget!, name)}", Limits[name], $"80% of its limit is used. The limit is {Limit(budget!, name)}.",
                "Raise the limit, or let the run stop there.");
        foreach (var name in budget?.Reached ?? [])
            yield return new("limit", $"{name} {Limit(budget!, name)}", Limits[name], $"Its limit of {Limit(budget!, name)} is reached. The remaining steps are held.",
                "Raise the limit, or stop the run.");
        if (wanted.Finished && !run.HasPendingWork && run.Status is "Succeeded" or WorkflowStore.WithGaps or "Failed")
            yield return new("finished", $"{run.Resumes?.Length ?? 0}");
        if (wanted.Failed)
            foreach (var step in new WorkflowRecovery(store, jobs).Plan(run).Steps.Where(s => s.State == "failed"))
                yield return new("failed", step.JobId.ToString(), step.Title, Words(step.Cause), step.Cause == FailureCauses.SignIn
                    ? "Sign in to the agent, then choose Resume run." : "Fix the cause, then choose Resume run.");
        var tree = Tree(run).ToList();
        var activeJobs = tree.SelectMany(r => r.JobIds).Select(jobs.GetJob).OfType<JobState>().ToList();
        // L2-337 AC3: an agent signed out during a run emits a sign-in event so the owner can get an email.
        foreach (var job in activeJobs.Where(j => j.Status is JobStatus.Queued or JobStatus.Running
            && (j.LastAttempt?.Cause == FailureCauses.SignIn || unrunnable.WaitingFor(j)?.Reason == JobWaiting.AgentSignedOut)))
            yield return new("sign-in", $"{job.JobId}:{job.AttemptCount}:{job.UpdatedTimestamp}",
                job.Draft.Title, "The agent is signed out.", "Sign in to the agent again so the job can run.");
        var held = tree.SelectMany(Held).ToList();
        if (wanted.Review)
            foreach (var e in held) yield return e;
        if (wanted.Stalled > 0 && run.HasPendingWork && budget is not { Reached.Length: > 0 } && Stalled(tree, held, wanted, now) is { } stalled) yield return stalled;
    }

    private static readonly Dictionary<string, string> Limits = new()
    {
        ["elapsed"] = "Elapsed time", ["agent"] = "Agent time", ["attempts"] = "Attempts", ["usage"] = "Reported usage",
    };

    private static string Limit(BudgetState budget, string name) => name switch
    {
        "elapsed" => FormattableString.Invariant($"{budget.Limits!.ElapsedHours} h"),
        "agent" => FormattableString.Invariant($"{budget.Limits!.AgentHours} h"),
        "attempts" => FormattableString.Invariant($"{budget.Limits!.Attempts}"),
        _ => FormattableString.Invariant($"${budget.Limits!.UsageUsd}"),
    };

    private IEnumerable<WorkflowRun> Tree(WorkflowRun run) =>
        (run.SubRuns ?? []).Where(s => !s.Deferred).Select(s => store.Get(s.RunId)).OfType<WorkflowRun>().SelectMany(Tree).Prepend(run);

    /// <summary>The task lists, and the single tasks, that wait for the owner's approval.</summary>
    private IEnumerable<WorkflowEvent> Held(WorkflowRun run)
    {
        foreach (var batch in tasks.ForRun(run.Id).Where(b => b.State is "Review" or "Auditing"))
        {
            if (batch.State == "Review" && batch.Tasks.All(t => t.JobId is null))
            {
                yield return new("review", $"{batch.ParentId} first", Title(run, batch.CardId), "Its task list waits for approval.",
                    "Read the tasks, then queue or dismiss them.");
                continue;
            }
            for (var i = 0; i < batch.Tasks.Length; i++)
                if (batch.Tasks[i] is { JobId: null, Check: { Hold: true } check } task)
                    yield return new("review", $"{batch.ParentId} {i} {task.Title}", task.Title, check.Because switch
                    {
                        HoldReasons.Final => "All tasks are accepted. The final verification waits for approval.",
                        HoldReasons.Repeated => "Rejected twice for the same reason.",
                        HoldReasons.Cancelled => "It was cancelled.",
                        HoldReasons.Rejected => "The final verification was rejected.",
                        _ => "Its tries are used up.",
                    }, check.Because == HoldReasons.Final ? "Queue it, or dismiss it." : "Read why, then queue another try or dismiss it.");
        }
    }

    /// <summary>Nothing started or ended and no agent did anything for as long as the owner chose, not counting sleep.</summary>
    private WorkflowEvent? Stalled(List<WorkflowRun> tree, List<WorkflowEvent> held, EmailPolicy wanted, DateTimeOffset now)
    {
        var active = tree.SelectMany(r => r.JobIds).Select(jobs.GetJob).OfType<JobState>().ToList();
        var last = active.SelectMany(j => new[] { j.CreatedAt, j.StartedAt, j.CompletedAt, j.Run?.ActiveAt }).OfType<DateTimeOffset>()
            .Append(tree[0].CreatedAt).Max();
        var from = last.ToUnixTimeMilliseconds();
        if (now - last - TimeSpan.FromMilliseconds(scores.Slept(from, now.ToUnixTimeMilliseconds())) < TimeSpan.FromMinutes(wanted.Stalled)) return null;
        var cause = $"No progress for {wanted.Stalled} minutes. ";
        WorkflowEvent Event(string step, string why, string action) => new("stalled", $"{from}", step, cause + why, action);
        if (active.FirstOrDefault(j => j.Status == JobStatus.Running) is { } running)
            return Event(running.Draft.Title, "It is running, but its agent has gone quiet.", "Open the job. If it hangs, cancel it and choose Resume run.");
        foreach (var job in active.Where(j => j.Status == JobStatus.Queued))
            if (unrunnable.WaitingFor(job) is { } waiting)
                return Event(job.Draft.Title, waiting.Message, waiting.Reason switch
                {
                    JobWaiting.AgentSignedOut => "Sign in to the agent again.",
                    JobWaiting.AgentLimit => "Wait for the limit to reset, or allow another agent.",
                    JobWaiting.AllBusy => "Wait, or let another computer take jobs.",
                    _ => "Open the job to see what it needs.",
                });
        if (active.FirstOrDefault(j => j.Status == JobStatus.Queued) is { } queued)
            return Event(queued.Draft.Title, "No computer has taken it.", "Check that Tutti accepts jobs on one of your computers.");
        // The owner heard about this one already.
        if (held.Count > 0) return wanted.Review ? null : Event(held[0].Step!, held[0].Cause!, held[0].Action!);
        foreach (var r in tree)
            foreach (var pause in (r.Pauses ?? []).Where(p => p.Status == "Paused"))
                return pause.Email != "Off" ? null : Event(Title(r, pause.CardId), "It is paused.", r.Definition.Cards.First(c => c.Id == pause.CardId).Decision is null ? "Follow its instructions, then choose Continue." : "Follow its instructions, then decide.");
        return Event(tree[0].Definition.Title, "It waits for another step.", "Open the run to see where it is.");
    }

    private static string Title(WorkflowRun run, int card) =>
        run.Definition.Cards.First(c => c.Id == card).Title is { Length: > 0 } title ? title : $"Step {card}";

    private static string Words(string? cause) => cause switch
    {
        FailureCauses.AgentError => "The agent ended with an error.",
        FailureCauses.UsageLimit => "The agent reached its usage limit.",
        FailureCauses.SignIn => "The agent is signed out.",
        FailureCauses.Stalled => "The agent stopped doing anything.",
        FailureCauses.TimedOut => "It ran out of time.",
        FailureCauses.Interrupted => "It was interrupted.",
        FailureCauses.Checkout => "The repository could not be checked out.",
        FailureCauses.Inputs => "Something it needs was not available.",
        FailureCauses.OutputRejected => "Its answer was not in the expected form.",
        FailureCauses.ReportedBlocker => "The agent reported that it could not finish.",
        FailureCauses.ReviewModified => "The review-only job modified the code.",
        FailureCauses.Check => "A step verification check failed.",
        _ => "It failed.",
    };

    /// <summary>The run whose email is due: its first event is old enough, or it is over and nothing can be added.</summary>
    private Guid? Due(DateTimeOffset now) => Ids("""
        SELECT e.run_id FROM workflow_events e JOIN workflow_runs r ON r.id = e.run_id WHERE e.email = 'Pending'
        GROUP BY e.run_id HAVING MIN(e.at) <= $due OR MAX(r.reported) = 0 ORDER BY MIN(e.at) LIMIT 1;
        """, ("$due", (now - Together).ToUnixTimeMilliseconds())) is [var id] ? id : null;

    /// <summary>Takes everything that is pending for one run.</summary>
    internal RunEmail? Claim()
    {
        if (Due(time.GetUtcNow()) is not { } id || store.Get(id) is not { } run) return null;
        var ids = new List<long>();
        var events = new List<WorkflowEvent>();
        using (var connection = database.Open())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                UPDATE workflow_events SET email = 'Sending' WHERE run_id = $run AND email = 'Pending'
                RETURNING id, kind, key, step, cause, action;
                """;
            cmd.Parameters.AddWithValue("$run", id.ToString());
            using var reader = cmd.ExecuteReader();
            string? Text(int i) => reader.IsDBNull(i) ? null : reader.GetString(i);
            while (reader.Read())
            {
                ids.Add(reader.GetInt64(0));
                events.Add(new(reader.GetString(1), reader.GetString(2), Text(3), Text(4), Text(5)));
            }
        }
        var states = Tree(run).SelectMany(r => r.Jobs.Select(j => j.Status)
            .Concat((r.TaskLists ?? []).SelectMany(b => b.Jobs).Where(t => t.JobId is not null).Select(t => t.Status))).ToList();
        return new(id, run.Definition.Title, [.. ids], [.. events], states.Count(s => s == "Succeeded"), states.Count(s => s == "Failed"),
            states.Count(s => s is WorkflowStore.Skipped or "Cancelled"), TimeSpan.FromMilliseconds(scores.ForRun(id)!.ElapsedMs));
    }

    internal void Finish(RunEmail email, string result)
    {
        using var connection = database.Open();
        Run(connection, null, "UPDATE workflow_events SET email = $result WHERE email = 'Sending' AND id IN (SELECT value FROM json_each($ids));",
            ("$result", result), ("$ids", System.Text.Json.JsonSerializer.Serialize(email.Ids)));
    }

    /// <summary>What became of the run's emails that did not go out: <c>Missing</c> (no account) or <c>Failed</c>.</summary>
    internal string? Problem(Guid run)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT email FROM workflow_events WHERE run_id = $run AND email IN ('Missing', 'Failed') ORDER BY id DESC LIMIT 1;";
        cmd.Parameters.AddWithValue("$run", run.ToString());
        return cmd.ExecuteScalar() as string;
    }

    internal void Retry(Guid run)
    {
        using (var connection = database.Open())
            if (Run(connection, null, "UPDATE workflow_events SET email = 'Pending' WHERE run_id = $run AND email IN ('Missing', 'Failed');",
                ("$run", run.ToString())) == 0)
                throw new WorkflowException("This run has no email to retry.", conflict: true);
        notifications.Wake();
    }

    private static int Run(SqliteConnection connection, SqliteTransaction? tx, string sql, params (string Name, object? Value)[] values)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in values) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd.ExecuteNonQuery();
    }

    private List<Guid> Ids(string sql, params (string Name, object Value)[] values)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in values) cmd.Parameters.AddWithValue(name, value);
        using var reader = cmd.ExecuteReader();
        var ids = new List<Guid>();
        while (reader.Read()) ids.Add(Guid.Parse(reader.GetString(0)));
        return ids;
    }
}
