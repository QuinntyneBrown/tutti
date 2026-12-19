# 026 — Job detail drawer

**Status:** Open · **Claimed by:** stream C · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

Selecting a card opens a drawer with the job's status, draft, node, attempt history, timestamps, dependencies and result, deep-linkable by job ID.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC3-AC4 and the detail fields; output in slices 062-063; Cancel in slice 054)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/job-detail/README.md`
- Mocks: `docs/mocks/dialogs/job-detail`

## Depends on

- [023 — Job board](023-job-board.md)

## Scope

- Drawer route parameter so `/?job=<id>` (or the chosen URL scheme) opens it; "Job not found" state.
- Event history list from `/api/jobs/{id}/events`.
- Busy, failed, succeeded and job-failed states.

## Out of scope

- Live output (slices 062-063).
- Cancel and Retry buttons (slices 054-055).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-038 AC3-AC4.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
