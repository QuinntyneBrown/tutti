# 372 — Start saved job templates in tablet mode

**Status:** Open · **Type:** Slice · **Journey:** J28 · **Effort:** 0.5 days

Epic [366 — Create, run and schedule templated jobs](366-epic-templated-jobs.md)

## Goal

From tablet New job, the owner can tap a saved job template, enter parameter values (via the shared parameter dialog) and/or override the model tier, start the job, and follow it in tablet mode.

## Requirements

- [L2-318](../specs/L2.md#l2-318-job-templates-in-tablet-mode) — Job templates in tablet mode

## Design

- Magic Patterns — to be confirmed
- HTML mocks — to be added under `docs/mocks/pages/tablet-new-job/`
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

Depends on [367](367-job-templates-api.md) and [369](369-new-job-template-controls.md).
