# 370 — Browse, open, upload, download and delete job templates from Jobs

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 1.5 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

From the Jobs panel beside Schedules, the owner can open a Templates dialog to search, open as draft, quick-run, upload/download `.job.json` files and delete saved job templates with revision safety.

## Requirements

- [L2-316](../specs/L2.md#l2-316-job-template-controls) — Job template controls

## Design

- [Magic Patterns · Templated jobs](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=aA7KCcCaJvM79r98GbT9Js)
- HTML mocks — [default](../mocks/dialogs/job-templates/default.html), [loading](../mocks/dialogs/job-templates/loading.html), [empty](../mocks/dialogs/job-templates/empty.html), [error](../mocks/dialogs/job-templates/error.html), [confirm-delete](../mocks/dialogs/job-templates/confirm-delete.html), [upload-error](../mocks/dialogs/job-templates/upload-error.html)
- Detailed design — [Job templates](../detailed-designs/jobs/job-templates/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, reused existing design tokens and library dialog/form components
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Depends on [369](369-new-job-template-controls.md).
