# 025 — New job dialog

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 4 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

A user queues a job from the board in a dialog that validates fields, shows server errors next to fields, and confirms with a toast, including the deduplicated case.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog (AC1-AC3; AC4 lands with slice 049; dependency picker lands with slice 060)

## Design

- [Detailed design](../detailed-designs/web-ui/new-job-dialog/README.md)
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

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Magic Patterns: the NewJobDialog (segmented kind, priority and attempts; tag input; push switch) is the design. The dialog and notification mocks now show the Magic Patterns factory behind them, and the New job mocks use segmented fields.
- Design system: `.segmented--field` on the Button group page; dialog accessibility notes (inert page, focus trap, focus return, form summary).
- The toast's View job links to `?job=<id>`; the detail drawer reads it in 026.
- Checked in the live app with Playwright: focus starts on the title, empty fields are caught, a http:// repository gets the server's error next to the field, and a good draft closes with "Job queued".
- The dialog is lazy-loaded (`@defer`, 7.5 KB compressed); the initial bundle is 110.7 KB.
