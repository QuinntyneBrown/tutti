# 341 — Return to desktop mode from any tablet page

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 1 day

## Goal

On the computer running Tutti, the owner can go back to the desktop in one tap from any tablet page, without finding Setup. Paired tablets keep their existing access. Part of [324](324-epic-tablet-mode.md).

## Requirements

- [L2-297](../specs/L2.md#l2-297-tablet-mode) — Tablet mode
- [L2-302](../specs/L2.md#l2-302-set-up-tablet-mode) — Set up tablet mode
- [L2-303](../specs/L2.md#l2-303-across-the-room) — Across the room
- [L2-304](../specs/L2.md#l2-304-pair-a-tablet) — Pair a tablet
- [L2-305](../specs/L2.md#l2-305-full-screen-throughout-tablet-mode) — Full screen throughout tablet mode
- [L2-306](../specs/L2.md#l2-306-return-to-desktop-mode) — Return to desktop mode

## Design

- [Magic Patterns · Tablet mode](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu) has a `device` control for `host` and `paired`. Check Now, Setup, Across the room, dialogs and unsupported full screen.
- Mocks show [Now](../mocks/pages/tablet/default.html), [right-handed portrait](../mocks/pages/tablet/portrait-right.html), [Across the room](../mocks/pages/tablet/glance.html), [no full screen](../mocks/pages/tablet/full-screen-unavailable.html), [a dialog](../mocks/pages/tablet/job-cancel.html), [host Setup](../mocks/pages/tablet/setup.html) and [paired Setup](../mocks/pages/tablet/setup-paired.html). The destination is [Jobs](../mocks/pages/factory/default.html).
- [Tablet layout](../design-system/components/touch-layout.html) documents the action slot, labels, touch targets and responsive layout.
- [Tablet mode](../detailed-designs/web-ui/tablet-mode/README.md)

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

The owner’s words were “tablet view needs a way to go back to desktop mode”.

The preview uses Tutti App’s existing return to the factory. The static mocks show the states. Like issue 340, the app and mocks use the bottom bar below 576 px even in landscape. Checked 39 states at 320, 360, 768 and 1280 px in both themes. The mock checker reported no errors and the same 87 unrelated metadata warnings in Factory and Workflows. All 138 design system pages and 79 contrast checks per theme passed.

Five [browser tests](../../frontend/e2e/tablet-desktop.spec.ts) first failed because Desktop was missing. The checks now cover touch and keyboard use, the startup preference, a new job draft, wake lock release, pairing restrictions, dialogs and narrow screens with a warning. All 72 tablet, pairing, full screen and maximized graph checks passed. The production build, 857 frontend unit tests and `npm test` passed.

Playwright also verified entering and leaving full screen, returning from Across the room, and reopening Jobs in Chromium and WebKit with ten viewport sizes from 320 × 640 to 1366 × 1024.
