# 554 — Hold back a job that is interrupted again and again

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

A job that brings its node down no longer stops the other jobs at every restart, and a single crash doesn't count against a job.

## Requirements

- [L2-361](../specs/L2.md#l2-361-hold-back-a-job-that-is-interrupted-again-and-again) — Hold back a job that is interrupted again and again

## Design

- [Interrupted again and again](../detailed-designs/lifecycle/startup-recovery/README.md#interrupted-again-and-again-554-l2-361)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L1-009 and L1-032 already cover it)
- [x] 2. Journeys updated at start
- [x] 3. N/A (existing wait display) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (existing wait display) — HTML mocks match the design (UI)
- [x] 5. N/A (existing wait display) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Found by reading the code. The ledger of this computer holds no such interruption yet.

[552](552-continue-without-step.md) counted a crash like any other failed attempt, so three crashes in a row would have made a workflow go on without a step that did nothing wrong.
