# 487 — Choose a computer by name for jobs and workflows

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

## Goal

Choose Default, Locally, Externally or By computer name (external only). Keep named work queued for the chosen computer when unavailable.

## Requirements

- [L2-346](../specs/L2.md#l2-346-run-jobs-and-workflows-locally-externally-or-by-default) — execution placement

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=w9CNabtpv9Ypis2nSTknte)
- [Job](../mocks/dialogs/local-only/named.html), [workflow](../mocks/dialogs/local-only/workflow-named.html) and [form pattern](../design-system/patterns/forms.html#local-only)
- [Detailed design](../detailed-designs/jobs/local-only/README.md)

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

Extends [431](431-execution-placement-locally-externally-default.md) with a specific factory computer.

The three-node acceptance test initially returned HTTP 400 for a named target.
Browser tests initially could not find the fourth option. The tests now cover
waiting for the selected ID, readiness, duplicate submission across destinations,
job and workflow requests, and the full editor template round trip. Named work
requires an updated worker advertising its own computer capability.
