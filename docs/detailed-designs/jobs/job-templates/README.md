# Job templates

## Overview

A job template stores a reusable standalone job definition — title, prompt, optional repository, capabilities, priority, retry limit, branch publishing, local-only scope, model tier and optional parameter definitions with wizard guidance. Saving a template creates no jobs and never leaves this computer. Running a template resolves its parameters once and submits a fresh standalone job through the normal ledger and deduplication pipeline.

## Description

**Shared core.** Job templates are composed of the exact same building blocks as workflow templates:

- `WorkflowParameters` (`ValidateJob`, `ResolveJob`) enforces identical name rules (`^[A-Za-z_][A-Za-z0-9_-]{0,63}$`), uniqueness, default length (65,536), wizard setting limits, single-pass non-recursive `{{name}}` substitution, literal preservation when unparameterized, and 65,536-character expanded prompt budget. `{{job.name}}` and `cardId` are rejected on standalone job templates because there is only one scope.
- `TemplateTable` provides the shared local-only SQLite CRUD (`Read`, `Save`, `Delete`) used by both `workflow_templates` and `job_templates`, enforcing factory membership, idempotent identical-JSON retry, optimistic `revision` checks (`409 Conflict` on stale update/delete), and no work started on save. `LedgerStore.ClearAll()` clears `job_templates` alongside `workflow_templates` when leaving the factory.
- `WorkflowFileEndpoints` shares strict `FileJson`/`CompactJson` options (`AllowDuplicateProperties = false`, `RespectNullableAnnotations = true`, `UnmappedMemberHandling = Disallow`) and 1 MiB attachment export helpers with `JobTemplateEndpoints` (`format: "tutti.job"`, `version: 1`, `.job.json`, `Cache-Control: no-store`).

**Owner API.** `JobTemplateEndpoints` maps under the same owner group as `WorkflowEndpoints` (`RequireOwner()`, storage health `503`, factory membership `409`, `WorkflowException` → `400`/`409`, 1 MiB body limit):

- `GET /api/jobs/templates` — summaries sorted case-insensitively (`id`, `title`, `parameterCount`, `revision`, `modelTier`, `localOnly`).
- `GET /api/jobs/templates/{id:guid}` — full template (`id`, `definition`, `revision`).
- `POST /api/jobs/templates` — save/update with optimistic `revision`.
- `DELETE /api/jobs/templates/{id:guid}?revision=N` — delete if revision matches; prior jobs remain intact.
- `POST /api/jobs/templated` — validate, resolve via `WorkflowParameters.ResolveJob`, refuse sign-in capabilities and publish-without-repository, and submit through `JobSubmission.Submit` returning `202 Accepted` (`{ jobId, status, deduplicated, waiting }`).
- `GET /api/jobs/templates/{id:guid}/download`, `POST /api/jobs/templates/download`, `POST /api/jobs/templates/upload` — `.job.json` file exchange.

**UI (slices 369–370, 372–373).** `NewJobDialog` adapts a standalone job into a single virtual `WorkflowCard` and reuses `WorkflowParametersEditor`, `WorkflowWizardConfig`, `WorkflowParameterDialog` (`kind="job"`), `WorkflowWizard` (`kind="job"`), `WorkflowTextEditor` (Monaco + Gemini Nano) and `ScheduleFields`. `JobTemplatesDialog` sits beside `SchedulesDialog` in `JobsPanel`. `TabletNewJob` displays saved job templates as touch cards and opens `WorkflowParameterDialog` (`kind="job"`). For full-page editing with a virtualized template list and Monaco `Prompt`/`JSON` modes, see [Job editor](../job-editor/README.md).

**Client API & CLI (slice 371).** Mirrors `L2-285`: `GET /api/client/job-templates`, `POST /api/client/job-templates/{id}/jobs`, `tutti job-templates`, `tutti run <template>`, and `WorkflowChoice` in `ClientDrawer`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-314](../../../specs/L2.md#l2-314-job-templates-parameters-and-file-exchange) | [L1-006](../../../specs/L1.md#l1-006-job-submission-from-the-ui) | Save, edit, delete, run and exchange job templates via the owner API. |
| [L2-315](../../../specs/L2.md#l2-315-schedule-templated-jobs) | [L1-028](../../../specs/L1.md#l1-028-scheduled-work) | Schedule templated jobs through `/api/schedules`. |
| [L2-316](../../../specs/L2.md#l2-316-job-template-controls) | [L1-006](../../../specs/L1.md#l1-006-job-submission-from-the-ui) | Author, run, schedule, browse, upload, download and delete job templates in the UI. |
| [L2-317](../../../specs/L2.md#l2-317-clients-start-saved-job-templates) | [L1-020](../../../specs/L1.md#l1-020-client-programs-and-tokens) | Start saved job templates from Client API, Settings and `tutti` CLI. |
| [L2-318](../../../specs/L2.md#l2-318-job-templates-in-tablet-mode) | [L1-033](../../../specs/L1.md#l1-033-tablet-mode) | Start saved job templates in tablet mode. |

## Architecture

```mermaid
flowchart LR
    Owner["Owner UI / API"] --> JTE["JobTemplateEndpoints"]
    JTE --> JT["JobTemplates"]
    JT --> TT["TemplateTable (SQLite)"]
    JTE --> WP["WorkflowParameters\nValidateJob / ResolveJob"]
    JTE --> JS["JobSubmission (Ledger)"]
    JTE --> WF["WorkflowFileEndpoints\n(shared FileJson helpers)"]
```
