# 375 — Remember provider limits and detect quota recovery

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 2 days

## Goal

Keep work moving on a fallback after a restart. Return to the preferred agent when its usage report confirms capacity.

## Requirements

- [L2-271](../specs/L2.md#l2-271-usage-limits-and-sign-in) — Usage limits and sign-in

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md#usage-limits-and-sign-in)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns N/A — backend changes only
- [x] 4. HTML mocks N/A — backend changes only
- [x] 5. Design system N/A — backend changes only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

[Issue 374](374-automatic-provider-fallback.md) found repeated Claude launches after redeployment. Keep account data local and avoid synthetic model requests.
