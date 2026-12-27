# 323 — Open the Workflows page on what needs you

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

The Workflows page opens on what needs the owner, what is running and what just finished. **Find or start** opens any workflow or run from the keyboard. Part of [320](320-epic-clearer-workflows-page.md).

## Requirements

- [L2-295](../specs/L2.md) — Workflows overview
- [L2-296](../specs/L2.md) — Find or start a workflow

## Design

- [Exploration 1, Needs you first](../design-explorations/workflows-page/1-needs-you-first.html)
- [Magic Patterns: Workflows page · 320](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nwPzdqd63G7hqkhCLBuazP)
- [Mocks](../mocks/pages/workflows-page/default.html)
- [Detailed design](../detailed-designs/web-ui/workflows-page/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI): N/A, the sections and the dialog use existing components
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Needs the run facts from [322](322-workflow-run-facts.md).
