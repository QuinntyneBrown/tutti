# 552 — Go on without a step that may be missing

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

A workflow step that the owner set to "continue" no longer holds up its workflow for ever when its job keeps failing.

## Requirements

- [L2-359](../specs/L2.md#l2-359-go-on-without-a-step-that-may-be-missing) — Go on without a step that may be missing
- [L2-276](../specs/L2.md#l2-276-what-happens-when-a-step-fails) — What happens when a step fails

## Design

- [When a step fails](../detailed-designs/workflows/run-workflow/README.md#when-a-step-fails)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L1-032 already covers it)
- [x] 2. Journeys updated at start
- [x] 3. N/A (existing statuses and texts) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (existing statuses and texts) — HTML mocks match the design (UI)
- [x] 5. N/A (existing statuses and texts) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Epic [510](510-universal-evaluation.md) made every failed attempt go back to the queue. A step with `continue` was skipped only when its job ended as failed, and no worker ends a job that way any more. One workflow on this computer has the choice on 27 of its 28 steps.

Two tests of [299](299-step-failure-policy.md) had failed since then and pass again. Four others in `WorkflowStepFailureTests` still fail: they expect a job to end as failed, for `repair` and for a step without a choice. A job now repairs itself instead.
