# 481 — Redesign workflow report cards

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Compare workflow health at a glance. Open one report to investigate failures, check machines and manage jobs.

## Requirements

- [L2-335](../specs/L2.md#l2-335-workflow-report-cards) — Workflow report cards
- [L2-336](../specs/L2.md#l2-336-report-card-restarts) — Report card restarts

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=oUjBB9L25hVkqnph69P6CJ) · [Detail](../mocks/pages/report-cards/detail.html) · [Mocks](../mocks/pages/report-cards/default.html)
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

Keep desktop and paired tablet access, downloads and restart safeguards.

All steps apply. The first browser run found tables in the list and no detail links or missing-report state. Coverage includes reload, return, phone layout, tablet controls and download. The preview state selector is design-only.
