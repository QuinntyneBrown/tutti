# 027 — Job toasts

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 2 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

Job started, succeeded, failed and cancelled events raise toasts that stack, offer an action to open the job, and are announced politely at most every 2 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-056](../specs/L2.md#l2-056-accessibility) — Accessibility (AC3: polite announcements, batched)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/job-toasts/README.md`](../detailed-designs/web-ui/job-toasts/README.md)
- Magic Patterns: Tutti App design, Factory screen, toasts (`toast` arg: started, succeeded, deduplicated, failed, cancelled, stacked)
- Mocks: `docs/mocks/notifications/job-toast`

## Depends on

- [022 — Client real-time service and stores](022-client-realtime-service.md)

## Scope

- Toast service and stack from the design system; info, success, warning, danger, with-action and stacked states.
- Live region batching.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Toasts appear for status transitions from the store; L2-056 AC3 batching.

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

- 2026-12-19: completed. `JobToasts` (`frontend/projects/tutti/src/app/core/job-toasts.ts`) raises Job started, Job succeeded, Job failed and Job cancelled from the jobs list's status transitions, each opening the job. Acceptance tests: `core/job-toasts.spec.ts` (written first; failed with no toasts, then passed).
- L2-056 AC3: the batching was already in `LiveAnnouncer` and `JobStatusAnnouncer`. So the toasts don't announce every change again, `@tutti/components` gained `ToastOptions.announce` / `Toast.announce` (`aria-live="off"` on the toast), with unit tests and a note on the design system toast page.
- Magic Patterns is the design and the mocks in `docs/mocks/notifications/job-toast` match it. Intentional difference: Job started and Job cancelled carry **View job**, because the issue asks every job toast to open the job.
