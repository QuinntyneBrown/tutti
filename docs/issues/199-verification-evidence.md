# 199 — Require evidence before reporting a verification job passed

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Distinguish successful CLI exit from a completed test run. A worker that could not launch its test process must never report a passing verification.

## Requirements

- [L2-112](../specs/L2.md#l2-112-require-evidence-before-reporting-a-verification-job-passed) — Require evidence before reporting a verification job passed
- [L2-030](../specs/L2.md#l2-030-run-the-agent) — Run the agent
- [L2-066](../specs/L2.md#l2-066-json-output-that-matches-a-schema) — JSON output that matches a schema

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Job worker](../detailed-designs/agents/job-worker/README.md)

## Acceptance criteria

1. For an explicit verification contract, require a result tied to this attempt with a matching fixture version, actual runner exit, positive executed count and consistent totals. Missing, stale or malformed evidence and zero executed tests fail verification even if the agent exits zero. Preserve ordinary text jobs.
2. Record a distinct reason for workspace creation failure, subprocess launch failure, failed assertions and missing output. Preserve sanitized evidence. Never unlock dependent jobs on an unverified result.
3. Exercise Windows error 0xC0000142, a missing output file, zero assertions, a partial run and a complete passing run. Permit a bounded retry only after a fresh readiness check. Never silently relax isolation or switch agents.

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

The demo storage job exited successfully while its summary reported 17 planned assertions and zero executed. Add a harmless workspace write and subprocess check under the actual service identity to the explicit readiness test.
