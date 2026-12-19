# 025 — New job dialog

**Status:** Open · **Type:** Slice · **Journey:** J07 · **Effort:** 4 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

A user queues a job from the board in a dialog that validates fields, shows server errors next to fields, and confirms with a toast, including the deduplicated case.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog (AC1-AC3; AC4 lands with slice 049; dependency picker lands with slice 060)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/new-job-dialog/README.md`
- Mocks: `docs/mocks/dialogs/new-job`
- Mocks: `docs/mocks/notifications/job-toast`

## Depends on

- [023 — Job board](023-job-board.md)
- [013 — Deduplicate active jobs on one node](013-deduplicate-active-jobs.md)

## Scope

- Kind, title, prompt, repository URL and ref, capabilities tag input, priority, max attempts, push branch.
- Default, invalid, busy and failed states; focus management and trap.
- "Job queued" and "Already queued - showing existing job" toasts linking to the job.

## Out of scope

- Dependencies picker (slice 060).
- Capability warnings (slice 049).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-037 AC1-AC3.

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
