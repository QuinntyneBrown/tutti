# 427 — Publish workflow health report cards

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Read a short health assessment, next action, worker versions, progress and filing references without inspecting each job separately.

## Requirements

- [L2-335](../specs/L2.md#l2-335-workflow-report-cards) — Workflow report cards
- [L2-334](../specs/L2.md#l2-334-job-failure-issues) — Job failure issues

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=oUjBB9L25hVkqnph69P6CJ) · [Mocks](../mocks/pages/report-cards/default.html)
- [Detailed design](../detailed-designs/workflows/report-cards/README.md)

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

The machine starting each run owns one report. Include local, scheduled and chained runs. Use the existing worker issues from [426](426-failure-issues.md).

The card groups completed and remaining jobs by machine, with an unassigned row. Version differences lower the grade while a run is active. The page includes the ten latest finished runs. The preview state selector is design-only. Production entry points are Jobs and Workflows on desktop, Now and Workflows on tablet.

Acceptance checks cover first publication, refresh timing, restart, nested work, failure, resume, success, remote issue confirmation, paired access, both layouts, stale data, download and retry. The original API returned 404 and the original pages lacked report links. All definition-of-done steps apply.
