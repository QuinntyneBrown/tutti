# 400 — Expose artifact links to workflow consumers

**Status:** Open · **Type:** Slice · **Journey:** J25 · **Effort:** 1 day

## Goal

Expose artifact links to workflow consumers. Users can retrieve complete files independently of short job answers.

## Requirements

- [L2-324](../specs/L2.md#l2-324-artifact-library)

- [L2-097](../specs/L2.md#l2-097-download-artifacts-from-a-job-or-workflow-run)
- [L2-287](../specs/L2.md#l2-287-files-from-earlier-steps)

## Design

[Detailed design](../detailed-designs/jobs/job-artifacts/README.md)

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

Part of [394 — First-class artifacts](394-epic-artifacts.md).

[Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=eF9H2RoeneXMj4ZZRfWDy4) · [Mocks](../mocks/pages/artifacts/default.html) · [Library pattern](../design-system/patterns/data-tables-and-lists.html#artifact-library)
