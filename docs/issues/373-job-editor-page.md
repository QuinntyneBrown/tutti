# 373 — Full-page master-detail job editor

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 3 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

From **New job** (or **Templates**), owners can open a full-page, deep-linkable master-detail job editor featuring a Monaco editor (`Prompt` and `JSON` modes) beside a searchable, filterable, virtual-scrollable list of saved job templates. Clicking any template loads it into editor context and updates the URL.

## Requirements

- [L2-319](../specs/L2.md#l2-319-full-page-master-detail-job-editor) — Full-page master-detail job editor

## Design

- Magic Patterns — [Job editor · 373](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=ingHWgcVzq4z35PhRPL1Bd) & [Templated jobs](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=aA7KCcCaJvM79r98GbT9Js)
- HTML mocks — [default](../mocks/pages/job-editor/default.html), [new-draft](../mocks/pages/job-editor/new-draft.html), [json-mode](../mocks/pages/job-editor/json-mode.html), [loading](../mocks/pages/job-editor/loading.html), [empty](../mocks/pages/job-editor/empty.html), [no-results](../mocks/pages/job-editor/no-results.html), [error](../mocks/pages/job-editor/error.html), [not-found](../mocks/pages/job-editor/not-found.html), [dirty-confirm](../mocks/pages/job-editor/dirty-confirm.html), [confirm-delete](../mocks/pages/job-editor/confirm-delete.html), [New job](../mocks/dialogs/new-job/default.html)
- Detailed design — [Job editor](../detailed-designs/jobs/job-editor/README.md)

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

Owner's original request:
> WHEN clicking the new job, user shall have the option to open a full page Master Detail Job Editor with a monaco editor. There shall be a searchable, filterable robust virtaul scrollable list of templated jobs, clicking on the list item but the job in context for editing. Deep linkable

Aligned design decisions:
- Clicking **New job** keeps opening `NewJobDialog` (preserving 1-click submission and existing tests) with an **Open full editor** header action (`[tuttiDialogHeaderAction]`) that carries the current `JobDraftStore` draft to `/jobs/editor` (or `/jobs/editor/:templateId`). `JobTemplatesDialog` gains an **Editor** action per row.
- Detail pane uses Monaco Editor via the CSP-safe dynamic loader (`loadMonacoApi()`) in **Prompt** mode (with `{{param}}` highlighting, cursor-accurate token insertion, counter and optional Gemini Nano drafting) plus a **Prompt / JSON** toggle to edit and validate raw `.job.json` (`JobTemplateDefinition`).
- Master list uses existing `GET /api/jobs/templates` summaries with `CdkVirtualScrollViewport`, search (`q`), Parameters (`all | parameterized | plain`), Model tier (`all | default | frontier | deep-work | balanced | fast`), Scope (`all | shared | local`), and Sort (`title-asc | title-desc | params-desc`), persisted in URL query params.
