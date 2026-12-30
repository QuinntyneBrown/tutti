# 433 — Report unexpected attempts before retry

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

File a redacted incident even when a later attempt succeeds. Recover missed reports after restart.

## Requirements

- [L2-348](../specs/L2.md) — Report unexpected attempts before retry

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

WorkflowFailureResilienceTests, AutomaticRetryTests and JobFailureIssueTests cover first-attempt reporting, redaction, replay and an unwritable issue directory across a restart. Local delivery is durable. Git publication keeps its existing separate retry policy.
