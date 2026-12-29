# 379 — Show watcher and update status in Settings

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 3 days

## Goal

See whether this computer is current and its watcher healthy. Prepare a local upgrade in a terminal for review. Refresh desktop or tablet mode after deployment without leaving the app to find browser controls.

## Requirements

- [L2-322](../specs/L2.md#l2-322-settings-updates) — Settings updates
- [L2-323](../specs/L2.md#l2-323-refresh-the-ui) — Refresh the UI

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pr2KFVfdBkq6eUssAq3mGp) · [Settings](../mocks/dialogs/node-settings/default.html) · [Desktop](../mocks/pages/factory/full-screen.html) · [Tablet](../mocks/pages/tablet/default.html)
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

Reuse the watcher and the editable terminal prompt from issues 377 and 343.

Live verification on macOS exposed a missing global tool runtime in the service environment. Use the bundled CLI for status on all three platforms. The editable terminal still runs the installed tutti command in the owner’s shell.
