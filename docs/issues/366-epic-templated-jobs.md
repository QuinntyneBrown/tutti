# 366 — Epic: Create, run and schedule templated jobs

**Status:** Completed · **Type:** Epic · **Journey:** J07 · **Effort:** 11 days

## Goal

Tutti offers the user the ability to create, save, edit, delete, exchange, run and schedule templated jobs using the exact same code and rules as templated workflows — across the owner API, New job dialog (with parameter dialog, Monaco/Nano editor and wizard), Jobs Templates dialog, Client API / Settings / `tutti` CLI, and tablet mode.

## Slices, in order

- [x] [367 — Save, edit, delete, run and exchange job templates via the owner API](367-job-templates-api.md) — 1.5 days
- [x] [368 — Schedule templated jobs through the owner API](368-schedule-templated-jobs-api.md) — 1 day (depends on 367)
- [x] [369 — Author, run, schedule and wizard-configure templated jobs in New job](369-new-job-template-controls.md) — 2 days (depends on 367, 368)
- [x] [370 — Browse, open, upload, download and delete job templates from Jobs](370-job-templates-dialog.md) — 1.5 days (depends on 369)
- [x] [371 — Start saved job templates from Client API, Settings and tutti CLI](371-client-and-cli-job-templates.md) — 1.5 days (depends on 367)
- [x] [372 — Start saved job templates in tablet mode](372-tablet-job-templates.md) — 0.5 days (depends on 367, 369)
- [x] [373 — Full-page master-detail job editor](373-job-editor-page.md) — 3 days (depends on 367, 369, 370)

## Requirements

- [L2-314](../specs/L2.md#l2-314-job-templates-parameters-and-file-exchange) — Job templates, parameters and file exchange
- [L2-315](../specs/L2.md#l2-315-schedule-templated-jobs) — Schedule templated jobs
- [L2-316](../specs/L2.md#l2-316-job-template-controls) — Job template controls
- [L2-317](../specs/L2.md#l2-317-clients-start-saved-job-templates) — Clients start saved job templates
- [L2-318](../specs/L2.md#l2-318-job-templates-in-tablet-mode) — Job templates in tablet mode
- [L2-319](../specs/L2.md#l2-319-full-page-master-detail-job-editor) — Full-page master-detail job editor

## Notes

Owner's original request:
> tutti shall offer the user the ability to create, run and schedule templated jobs. Shall be the same code as what templated workflows are composed of. Same rules

Shared code and identical rules:
- Backend reuses `WorkflowParameters` (`ValidateJob`/`ResolveJob`, single-pass expansion, regex, wizard validation, 65,536 limit), `TemplateTable` (local SQLite CRUD, optimistic revision concurrency, idempotent retry, factory-leave cleanup), `ScheduleRequest`/`WorkSchedules`/`WorkflowService.Launch` (`kind = "job"`), and `WorkflowFileEndpoints` strict JSON attachment helpers.
- Frontend reuses `parameters.ts`, `wizard.ts`, `WorkflowParametersEditor`, `WorkflowParameterDialog`, `WorkflowTextEditor` (Monaco + Gemini Nano), `WorkflowWizardConfig`, `WorkflowWizard`, `ScheduleFields`, `SchedulesDialog`, and `WorkflowChoice`.
