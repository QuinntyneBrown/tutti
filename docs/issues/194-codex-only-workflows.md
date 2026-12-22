# 194 — Enforce Codex-only execution across workflows

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Let owners require Codex throughout a workflow and prevent fallback when it becomes unavailable.

## Requirements

- [L2-107](../specs/L2.md#l2-107-enforce-codex-only-execution-across-workflows) — Enforce Codex-only execution across workflows
- [L2-022](../specs/L2.md#l2-022-capability-matching) — Capability matching
- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-099](../specs/L2.md#l2-099-scheduled-launches) — Scheduled launches

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/workflows/run-workflow/README.md)

## Acceptance criteria

1. Persist the required agent through templates, imports, generated tasks, loops, schedules, retries and restarts. Apply the same constraint to every submitted job and recheck it at launch.
2. Explain conflicts with node policy, missing Codex or expired sign-in. Leave the job waiting when no eligible node exists. Preserve the existing behavior for unrestricted runs.
3. Verify with Codex, agy, Claude and Copilot installed in different orders. A Codex-only run must start zero alternative agents, including after a probe changes.
4. Support an explicit local list of allowed profiles that survives deployment. Do not probe disabled agents, advertise them, or report degraded health solely because an excluded profile is absent. Verify that a missing required Codex still degrades readiness.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 4. HTML mocks match the design (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 5. Design system updated (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [187 — Troubleshoot and self-heal a Tutti factory](187-factory-troubleshooting.md).

Dependencies — [193 — Detect expired agent sign-in before claiming work](193-agent-readiness.md).
