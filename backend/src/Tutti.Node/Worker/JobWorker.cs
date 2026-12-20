using System.Text;
using Tutti.Node.Agents;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Settings;
using Tutti.Node.Workspaces;

namespace Tutti.Node.Worker;

/// <summary>
/// Runs queued jobs on this node (L2-030). While the node has a free slot and an installed agent, it takes
/// the best queued job (highest priority, then oldest), writes <c>JobClaimed</c>, prepares the workspace,
/// writes <c>JobStarted</c>, runs the agent and writes <c>JobCompleted</c>. One job's failure never stops the loop.
/// Claiming between nodes (slice 050) replaces the direct claim here.
/// </summary>
public sealed class JobWorker(
    LedgerStore store,
    LocalLedger ledger,
    JobQueries queries,
    AgentRegistry agents,
    JobWorkspaces workspaces,
    IAgentRunner runner,
    OutputLog output,
    Security.Redactor redactor,
    NodeSettingsStore settings,
    NodeCapabilities capabilities,
    Observability.NodeMetrics metrics,
    TimeProvider time,
    ILogger<JobWorker> logger) : BackgroundService
{
    public const int SummaryLength = 4000;
    public static readonly TimeSpan IdlePoll = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim _wake = new(0, int.MaxValue);
    private readonly Dictionary<Guid, Task> _running = [];
    private readonly Dictionary<Guid, CancellationTokenSource> _runTokens = [];
    private readonly Dictionary<Guid, Func<Guid, LedgerEvent>> _stopping = [];
    private readonly Lock _gate = new();
    private int _holds;

    /// <summary>Concurrent job slots, from the node settings (L2-024).</summary>
    public int Slots => settings.Current.Slots;

    public int RunningCount { get { lock (_gate) return _running.Count; } }

    /// <summary>The jobs running on this node now, for its announcements (L2-008).</summary>
    public IReadOnlyList<Guid> RunningJobIds { get { lock (_gate) return _running.Keys.ToList(); } }

    /// <summary>Asks the loop to look for work now.</summary>
    public void Wake() => _wake.Release();

    /// <summary>Claims nothing new until the returned handle is disposed, for example while leaving the factory (L2-006).</summary>
    public IDisposable Hold()
    {
        Interlocked.Increment(ref _holds);
        return new Release(() => { Interlocked.Decrement(ref _holds); Wake(); });
    }

    private sealed class Release(Action release) : IDisposable
    {
        private int _done;
        public void Dispose() { if (Interlocked.Exchange(ref _done, 1) == 0) release(); }
    }

    /// <summary>
    /// Stops every run on purpose (L2-006 AC2): each run's agent is cancelled, and the run records the event
    /// <paramref name="onStop"/> builds for its job instead of a completion. Waits up to <paramref name="timeout"/>.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> StopAllAsync(Func<Guid, LedgerEvent> onStop, TimeSpan timeout)
    {
        List<Guid> ids;
        List<Task> runs;
        lock (_gate)
        {
            ids = _running.Keys.ToList();
            runs = _running.Values.ToList();
            foreach (var id in ids)
            {
                _stopping[id] = onStop;
                if (_runTokens.TryGetValue(id, out var cts)) cts.Cancel();
            }
        }
        if (runs.Count > 0)
        {
            var all = Task.WhenAll(runs);
            if (await Task.WhenAny(all, Task.Delay(timeout)) != all)
                logger.LogWarning("Some runs did not stop within {Timeout} s", timeout.TotalSeconds);
        }
        return ids;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        store.JobChanged += OnJobChanged;
        settings.Changed += OnSettingsChanged;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try { FillSlots(stoppingToken); }
                catch (Exception ex) { logger.LogError(ex, "Job worker loop error"); }

                // Wake on a ledger change or a finished run; poll as a fallback (real time, so a fake clock never stalls it).
                try { await _wake.WaitAsync(IdlePoll, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
        finally
        {
            store.JobChanged -= OnJobChanged;
            settings.Changed -= OnSettingsChanged;
        }
    }

    private void OnJobChanged(JobState job)
    {
        if (job.Status == JobStatus.Queued) Wake();
    }

    private void OnSettingsChanged(NodeSettings _) => Wake();

    private void FillSlots(CancellationToken stoppingToken)
    {
        // L2-024: a paused node claims nothing new, never more than its slots, and only the kinds it accepts.
        var current = settings.Current;
        while (Volatile.Read(ref _holds) == 0 && current.Accepting && RunningCount < current.Slots && agents.AnyInstalled)
        {
            var next = PickNext(current);
            if (next is null) return;
            var claimed = ledger.Record(new JobClaimed { JobId = next.JobId, Node = ledger.NodeId });
            if (store.GetJob(claimed.JobId) is not { Status: JobStatus.Running } running || running.Node != ledger.NodeId) continue;
            lock (_gate)
            {
                var run = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                _runTokens[running.JobId] = run;
                _running[running.JobId] = Task.Run(() => RunAsync(running, run.Token, stoppingToken), CancellationToken.None);
            }
        }
    }

    /// <summary>The best queued job this node can run: highest priority, then oldest.</summary>
    private JobState? PickNext(NodeSettings current)
    {
        var mine = capabilities.All; // L2-022: only jobs whose every required capability this node has
        string? cursor = null;
        var best = default(JobState);
        do
        {
            var page = queries.List(new JobQuery("queued", Limit: JobQueries.MaxLimit, Cursor: cursor));
            foreach (var summary in page.Items)
            {
                if (_running.ContainsKey(summary.JobId)) continue;
                var job = store.GetJob(summary.JobId);
                // Until the claim protocol (050), a node runs only the jobs it created: replicated jobs (044) stay with their creator.
                if (job is null || job.Status != JobStatus.Queued || job.CreatedBy != ledger.NodeId || !current.AcceptsKind(job.Draft.Kind)
                    || Scheduling.Eligibility.Missing(job.Draft, mine).Count > 0 || ProfileFor(job) is null) continue;
                if (best is null || job.Draft.Priority > best.Draft.Priority
                    || job.Draft.Priority == best.Draft.Priority && job.CreatedTimestamp < best.CreatedTimestamp)
                    best = job;
            }
            cursor = page.NextCursor;
        } while (cursor is not null);
        return best;
    }

    /// <summary>The installed agent profile for a job: the one its <c>agent:&lt;name&gt;</c> capability names, else the first installed.</summary>
    private AgentProfile? ProfileFor(JobState job)
    {
        var wanted = job.Draft.RequiredCapabilities.FirstOrDefault(c => c.StartsWith("agent:", StringComparison.Ordinal))?["agent:".Length..];
        var installed = agents.Statuses.Where(s => s.Installed && (wanted is null || s.Name == wanted)).Select(s => agents.Find(s.Name));
        return installed.FirstOrDefault();
    }

    private async Task RunAsync(JobState job, CancellationToken runToken, CancellationToken stoppingToken)
    {
        var nodeId = ledger.NodeId;
        output.Begin(job.JobId); // L2-038: live subscribers get lines until End
        try
        {
            var profile = settings.Apply(ProfileFor(job) ?? throw new InvalidOperationException("No installed agent for the job."));
            var executable = agents.StatusOf(profile.Name)?.Path ?? throw new InvalidOperationException($"Agent {profile.Name} has no path.");

            var workspace = await workspaces.PrepareAsync(job, runToken);
            if (!workspace.Succeeded)
            {
                logger.LogWarning("Job {JobId}: {Error}", job.JobId, workspace.Error);
                Complete(job, nodeId, JobOutcome.Failed, workspace.Error, null);
                return;
            }

            ledger.Record(new JobStarted { JobId = job.JobId, Node = nodeId });
            redactor.Refresh();
            var tail = new OutputTail(SummaryLength);
            var prompt = Preamble(job, workspace.Path!) + job.Draft.Prompt;
            var request = new AgentRunRequest(executable, AgentArguments.Build(profile, prompt, null, workspace.Path!), workspace.Path!, profile.Timeout);
            logger.LogInformation("Job {JobId}: starting agent {Agent} in {Workspace}", job.JobId, profile.Name, workspace.Path);

            var result = await runner.RunAsync(request, raw =>
            {
                var line = redactor.Redact(raw); // L2-048: before it is stored, streamed or summarised
                output.Append(job.JobId, line);
                tail.Add(line);
                return ValueTask.CompletedTask;
            }, runToken);

            // A runner may return, rather than throw, when its process is killed for a stop (L2-006).
            if (StopEvent(job.JobId) is { } stopped)
            {
                ledger.Record(stopped(job.JobId));
                logger.LogInformation("Job {JobId}: stopped", job.JobId);
                return;
            }
            logger.LogInformation("Job {JobId}: agent exited with code {ExitCode}{TimedOut}", job.JobId, result.ExitCode, result.TimedOut ? " (timed out)" : "");
            if (result.TimedOut) Complete(job, nodeId, JobOutcome.Failed, $"Timed out after {profile.Timeout.TotalSeconds:0} s", result.ExitCode);
            else if (result.StartError is not null) Complete(job, nodeId, JobOutcome.Failed, $"The agent could not be started: {result.StartError}", null);
            else if (result.ExitCode != 0) Complete(job, nodeId, JobOutcome.Failed, tail.ToString(), result.ExitCode);
            else if (job.Draft.PushBranch && workspace.BaseCommit is { } baseCommit)
            {
                // L2-030 AC5: push new commits to tutti/<jobId>; a failed push fails the job.
                var push = await workspaces.PushBranchAsync(job.JobId, workspace.Path!, baseCommit, runToken);
                if (push.Error is not null) logger.LogWarning("Job {JobId}: {Error}", job.JobId, push.Error);
                else if (push.Branch is not null) logger.LogInformation("Job {JobId}: pushed {Branch} at {Commit}", job.JobId, push.Branch, push.HeadCommit);
                Complete(job, nodeId, push.Error is null ? JobOutcome.Succeeded : JobOutcome.Failed, push.Error ?? tail.ToString(), result.ExitCode, push.Branch, push.HeadCommit);
            }
            else Complete(job, nodeId, JobOutcome.Succeeded, tail.ToString(), result.ExitCode);
        }
        catch (OperationCanceledException) when (StopEvent(job.JobId) is { } stop)
        {
            // Stopped on purpose, for example by leaving the factory (L2-006): record the requeue or cancel.
            try { ledger.Record(stop(job.JobId)); }
            catch (Exception ex) { logger.LogError(ex, "Could not record the stop of job {JobId}", job.JobId); }
            logger.LogInformation("Job {JobId}: stopped", job.JobId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down: the job stays Running on this node and start-up recovery requeues it (slice 057).
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Job {JobId} failed with an unexpected error", job.JobId);
            try { Complete(job, nodeId, JobOutcome.Failed, $"Unexpected error: {ex.Message}", null); }
            catch (Exception inner) { logger.LogError(inner, "Could not record the failure of job {JobId}", job.JobId); }
        }
        finally
        {
            output.End(job.JobId);
            lock (_gate)
            {
                _running.Remove(job.JobId);
                _stopping.Remove(job.JobId);
                if (_runTokens.Remove(job.JobId, out var cts)) cts.Dispose();
            }
            Wake();
        }
    }

    private Func<Guid, LedgerEvent>? StopEvent(Guid jobId)
    {
        lock (_gate) return _stopping.GetValueOrDefault(jobId);
    }

    private void Complete(JobState job, Guid nodeId, JobOutcome outcome, string? summary, int? exitCode, string? branch = null, string? headCommit = null)
    {
        ledger.Record(new JobCompleted
        {
            JobId = job.JobId, Node = nodeId, Outcome = outcome, Summary = redactor.RedactOrNull(summary), ExitCode = exitCode,
            Branch = branch, HeadCommit = headCommit,
        });
        // L2-054: job_duration_seconds, from JobStarted to now, for runs that started.
        if (store.GetJob(job.JobId) is { StartedAt: { } started }) metrics.JobFinished(time.GetUtcNow() - started);
    }

    /// <summary>The standard preamble (L2-030): job ID, workspace and the closing-summary instruction.</summary>
    public static string Preamble(JobState job, string workspace) =>
        $"""
        You are running as Tutti job {job.JobId} ({job.Draft.Kind.ToString().ToLowerInvariant()}: "{job.Draft.Title}").
        Your working directory is {workspace}. Work only inside it. Nobody is watching, so do not wait for input.
        When you have finished, end your output with a short summary of what you did and what is left to do.

        Task:

        """;

    /// <summary>Keeps the last N characters of output, line by line.</summary>
    private sealed class OutputTail(int max)
    {
        private readonly StringBuilder _text = new();
        private readonly Lock _gate = new();

        public void Add(string line)
        {
            lock (_gate)
            {
                if (_text.Length > 0) _text.Append('\n');
                _text.Append(line);
                if (_text.Length > max * 2) _text.Remove(0, _text.Length - max);
            }
        }

        public override string ToString()
        {
            lock (_gate) return _text.Length <= max ? _text.ToString() : _text.ToString(_text.Length - max, max);
        }
    }
}
