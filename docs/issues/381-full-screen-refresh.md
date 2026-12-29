# 381 — Hot reload the UI without leaving full screen

**Status:** Completed · **Type:** Slice · **Journey:** J27 · **Effort:** 2 days

## Goal

Refresh the current desktop or tablet route with the deployed UI while the same document stays in full screen.

## Requirements

- [L2-323](../specs/L2.md#l2-323-refresh-the-ui) — Refresh the UI

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pr2KFVfdBkq6eUssAq3mGp) · [Desktop](../mocks/pages/factory/full-screen.html) · [Tablet](../mocks/pages/tablet/full-screen.html) · [Refresh failure](../mocks/pages/tablet/refresh-failed.html) · [Controls](../design-system/components/full-screen-toggle.html)

- [Detailed design](../detailed-designs/cli/settings-updates/README.md)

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

Follow-up to [379](379-settings-updates.md). Reuse the existing controls.
