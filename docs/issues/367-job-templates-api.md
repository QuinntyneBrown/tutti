# 367 — Save, edit, delete, run and exchange job templates via the owner API

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 1.5 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

The owner API saves, lists, reads, updates, deletes, runs and exchanges (`.job.json`) reusable job templates with parameters and wizard metadata, sharing the exact same parameter engine, template revision store and file-exchange rules as workflows.

## Requirements

- [L2-314](../specs/L2.md#l2-314-job-templates-parameters-and-file-exchange) — Job templates, parameters and file exchange

## Design

- [Detailed design](../detailed-designs/jobs/job-templates/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — backend-only API and shared core refactor; UI covered in 369–372
- [x] 4. N/A — backend-only API and shared core refactor; UI covered in 369–372
- [x] 5. N/A — backend-only API and shared core refactor; UI covered in 369–372
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Refactors `WorkflowParameters` (`ValidateJob`, `ResolveJob`), extracts `TemplateTable` for `WorkflowTemplates` and `JobTemplates`, adds `job_templates` SQLite table + `ClearAll()` cleanup, shares strict JSON attachment helpers with `WorkflowFileEndpoints`, and maps `/api/jobs/templates` and `/api/jobs/templated`.
