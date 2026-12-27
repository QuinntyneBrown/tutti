# 340 — Keep Full screen in reach throughout tablet mode

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 1 day

## Goal

The owner can enter or leave full screen with one tap anywhere in tablet mode, without opening Setup, scrolling or losing their place. Part of [324](324-epic-tablet-mode.md).

## Requirements

- [L2-297](../specs/L2.md#l2-297-tablet-mode) — Tablet mode
- [L2-302](../specs/L2.md#l2-302-set-up-tablet-mode) — Set up tablet mode
- [L2-303](../specs/L2.md#l2-303-across-the-room) — Across the room
- [L2-305](../specs/L2.md#l2-305-full-screen-throughout-tablet-mode) — Full screen throughout tablet mode

## Design

- [Magic Patterns · Tablet mode](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu) has a `fullScreen` control for off, on, refused and unavailable. Try `glance`, `job-cancel`, `start-confirm` and `setup-consent` with either side.
- Mocks cover [off](../mocks/pages/tablet/default.html), [on](../mocks/pages/tablet/full-screen.html), [unsupported](../mocks/pages/tablet/full-screen-unavailable.html), [refused](../mocks/pages/tablet/full-screen-refused.html), [Across the room](../mocks/pages/tablet/glance.html) and [dialogs](../mocks/pages/tablet/job-cancel.html).
- The design system covers the [toggle](../design-system/components/full-screen-toggle.html), [layout](../design-system/components/touch-layout.html) and [dialog](../design-system/components/dialog.html).
- [Tablet mode](../detailed-designs/web-ui/tablet-mode/README.md)
- [Full screen](../detailed-designs/web-ui/full-screen/README.md)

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

The owner's words were “tablet view needs a full-screen button available at all times”.

The design simulates the browser state. The mocks keep Tutti’s existing full-height dialog on narrow screens and the bottom bar below 576 px even in landscape. Checked 39 tablet states at 360, 768 and 1280 px in both themes. The mock checker found no errors and 87 unrelated metadata warnings in Factory and Workflows. The design system passed all 138 pages and 79 contrast checks per theme.

The [browser tests](../../frontend/e2e/tablet-full-screen.spec.ts) first showed missing or scrolled-away buttons. A second test caught clipped dialog actions at 844 × 390 with the largest text. On short screens, the actions now scroll with the form under the fixed header. All 65 browser checks for tablet mode, pairing, desktop full screen and the maximized graph passed, as did the 855 frontend unit tests, production build and `npm test`.
