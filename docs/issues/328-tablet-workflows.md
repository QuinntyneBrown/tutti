# 328 — Answer and start workflows in tablet mode

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 3 days

## Goal

The owner approves, answers or continues a paused workflow, reviews its tasks, and starts a saved one, all by touch. Part of [324](324-epic-tablet-mode.md).

## Requirements

- [L2-301](../specs/L2.md) — Workflows in tablet mode

## Design

- [Magic Patterns: Tablet mode · 324](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu)
- [Mocks](../mocks/pages/tablet/default.html)
- [Detailed design](../detailed-designs/web-ui/tablet-mode/README.md)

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

Uses the same decision, resume and input parts as the workflow page. Building a workflow stays in the standard view, because it needs dragging and long text.
