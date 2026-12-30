# 432 — Recover interrupted workflow steps

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

Keep the same dependency graph through connector outages and resume from verified files.

## Requirements

- [L2-347](../specs/L2.md) — Recover interrupted workflow steps

## Design

- [Detailed design](../detailed-designs/workflows/attempt-recovery/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A, no UI changes)
- [x] 4. HTML mocks match the design (N/A, no UI changes)
- [x] 5. Design system updated (N/A, no UI changes)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Runner and ledger only. Steps 3–5 use existing states and controls. No new interface.

AutomaticRetryTests, ToolServerTests and InputFileTests cover recovery, cancellation, verified files and connector checks. The worker checkpoints collected files at the end of an attempt. Agents must publish the files they want to preserve. Use Resume run after the automatic retry budget is exhausted.
