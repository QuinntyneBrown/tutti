# 391 — Remove speculative tier warnings

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 0.5 days

## Goal

Choose a tier without a provider setup warning in either job form.

## Requirements

- [L2-312](../specs/L2.md#l2-312-select-a-model-tier-on-a-job) AC5

## Design

[New job](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) · [Editor](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=ingHWgcVzq4z35PhRPL1Bd) · [Dialog](../mocks/dialogs/new-job/invalid.html) · [Draft](../mocks/pages/job-editor/new-draft.html) · [Control](../design-system/components/segmented-control.html)

- [Detailed design](../detailed-designs/web-ui/new-job-dialog/README.md)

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

Keep submitted tier values, explicit capability checks and server errors.
