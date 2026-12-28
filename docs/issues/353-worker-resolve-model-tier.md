# 353 — Launch and resume agents with the tier's resolved model

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 0.5 days

## Goal

When a worker runs or resumes a job with a selected model tier, choose the highest-priority installed provider configured for that tier, pass its mapped model to the agent CLI, and record the resolved model on the run and in node telemetry. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent
- [L2-272](../specs/L2.md#l2-272-what-the-agent-reports-while-it-works) — What the agent reports while it works
- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) — Select a model tier on a job

## Design

- [Job worker](../detailed-designs/agents/job-worker/README.md)
- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend worker launch, resume, and telemetry only
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [350](350-node-settings-model-tiers-api.md), [351](351-job-draft-model-tier.md), and [352](352-model-tier-capabilities-and-eligibility.md).

### Implementation scope
- Update `JobWorker.ProfileFor(JobState)` (`backend/src/Tutti.Node/Worker/JobWorker.cs`):
  - When `job.Draft.ModelTier` is set, skip any installed profile whose effective tier mapping (`settings.Apply(profile).ResolveModel(tier)`) is null/empty.
  - Because `settings.Current.Agents` is ordered by owner priority, if the top provider is unavailable, suspended, or has that tier unmapped, the worker automatically selects the next installed provider that supports the tier.
- Update `JobWorker.RunAsync` (`JobWorker.cs`) and `AgentArguments.Resume` (`AgentProfiles.cs`):
  - Resolve `var model = profile.ResolveModel(tier);` once the effective `profile` is chosen via `settings.Apply(...)`.
  - Pass `model` into `AgentArguments.Build(profile, argument, model, workspace.Path!)` and `AgentArguments.Resume(profile, argument, session, workspace.Path!, model)`.
  - Preserve the critical rule from `AGENTS.md`: built-in profiles MUST keep `--dangerously-skip-permissions` (`agy`, `claude`) or `--yolo` (`codex`, `copilot`), and custom `Tutti:Agents:<name>:Arguments` templates remain verbatim (only substituting `{model}` if present in the template).
- Record the resolved model on `AgentRun` (`backend/src/Tutti.Node/Agents/AgentEvents.cs`):
  - Add `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Model { get; init; }` (validated in `AgentRun.IsValid`: `Model is null or { Length: <= 128 }`) and populate it in `JobWorker.RunAsync` so heartbeats and `JobCompleted` carry which concrete model actually ran.
- Update `JobWorker.Activity` and `WorkSource.cs` (`backend/src/Tutti.Node/Telemetry/WorkSource.cs`, APID 16):
  - Report the active run's resolved model (`activity.Run?.Model` / `activity.Model`) when a job is running, falling back to `DefaultModel`.
- Add acceptance tests verifying:
  - Each of the 4 tiers passes the exact configured model for `claude`, `codex`, `agy`, and `copilot`.
  - Owner overrides in Settings take precedence over built-in defaults.
  - Provider priority failover picks the second provider when the first lacks a model for that tier or is at a usage limit.
  - Resuming an interrupted session still passes the tier's model.
  - Jobs with `ModelTier == null` keep existing `DefaultModel` / optional-model behaviour.

### Out of scope for this slice
- Displaying the tier and model on the Job detail UI (see [360](360-job-detail-model-tier.md)).
