# 026 — Job detail drawer

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

Selecting a card opens a drawer with the job's status, draft, node, attempt history, timestamps, dependencies and result, deep-linkable by job ID.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC3-AC4 and the detail fields; output in slices 062-063; Cancel in slice 054)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/job-detail/README.md`](../detailed-designs/web-ui/job-detail/README.md)
- Magic Patterns: Tutti App design, Factory screen, `JobDetailDrawer` (overlay `job-detail`, states default, busy, failed)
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

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: completed. The drawer was built during the cut-over to `@tutti/components` (major-fixes) and is finished here against L2-038 AC3, AC4 and the detail fields. The acceptance tests are `job-detail.spec.ts` ("shows the result of a succeeded job, without Cancel or Retry", AC3) and `factory-page.spec.ts` ("shows Job not found for an unknown id", AC4); they were written failing with the drawer during the cut-over.
- The URL scheme is `/jobs/:id` (L2-038), not `/?job=<id>`.
- Magic Patterns: the JobDetailDrawer is the design; the mocks in `docs/mocks/dialogs/job-detail` show it over the Factory screen. The design system pages `drawer`, `status-track`, `description-list`, `output-log` and `error-page` cover its parts; nothing new was extracted.
- Step 4 difference: the output panel shows the recorded output read every 2 s until the stream arrives in 062.
