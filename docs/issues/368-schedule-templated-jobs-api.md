# 368 — Schedule templated jobs through the owner API

**Status:** Completed · **Type:** Slice · **Journey:** J26 · **Effort:** 1 day

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

The owner API schedules one-time, fixed-interval and weekly templated jobs using the existing `/api/schedules` pipeline (`kind: "job"`), resolving parameters with `WorkflowParameters.ResolveJob` at validation and launch time.

## Requirements

- [L2-315](../specs/L2.md#l2-315-schedule-templated-jobs) — Schedule templated jobs

## Design

- [Schedule work](../detailed-designs/scheduling/schedule-work/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — backend-only scheduling API; UI covered in 369
- [x] 4. N/A — backend-only scheduling API; UI covered in 369
- [x] 5. N/A — backend-only scheduling API; UI covered in 369
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Depends on [367](367-job-templates-api.md). Extends `ScheduleRequest` with optional `JobTemplate` alongside `Job` and `Definition`, reusing `Values` and `TemplateId`.
