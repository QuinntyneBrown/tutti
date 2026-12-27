# 326 — Follow, cancel and retry jobs in tablet mode

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 2 days

## Goal

While exercising, the owner sees which jobs run, wait, failed or are done, opens one, and cancels or retries it. Tutti can read the result aloud. Part of [324](324-epic-tablet-mode.md).

## Requirements

- [L2-299](../specs/L2.md) — Jobs in tablet mode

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

Reading long output while moving is hard, so the page shows the last lines and offers to read the result aloud.
