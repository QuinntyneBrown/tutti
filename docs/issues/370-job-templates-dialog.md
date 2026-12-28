# 370 — Browse, open, upload, download and delete job templates from Jobs

**Status:** Open · **Type:** Slice · **Journey:** J07 · **Effort:** 1.5 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

From the Jobs panel beside Schedules, the owner can open a Templates dialog to search, open as draft, quick-run, upload/download `.job.json` files and delete saved job templates with revision safety.

## Requirements

- [L2-316](../specs/L2.md#l2-316-job-template-controls) — Job template controls

## Design

- Magic Patterns — to be confirmed
- HTML mocks — to be added under `docs/mocks/dialogs/job-templates/`
- Detailed design — [Job templates](../detailed-designs/jobs/job-templates/README.md)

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

## Notes

Depends on [369](369-new-job-template-controls.md).
