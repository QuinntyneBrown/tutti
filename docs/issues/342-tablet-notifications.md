# 342 — Keep tablet screen controls clear of notifications

**Status:** Completed · **Type:** Slice · **Journey:** J28 · **Effort:** 1 day

## Goal

The owner can still tap Full screen or Desktop when several notifications arrive, even on a short screen at the largest text size. Part of [324](324-epic-tablet-mode.md).

## Requirements

- [L2-265](../specs/L2.md#l2-265-toast-notifications-dismiss-themselves) — Toast notifications dismiss themselves
- [L2-305](../specs/L2.md#l2-305-full-screen-throughout-tablet-mode) — Full screen throughout tablet mode
- [L2-306](../specs/L2.md#l2-306-return-to-desktop-mode) — Return to desktop mode

## Design

- [Magic Patterns · Tablet mode](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=crqKTfmHvhgyne2vxDhHWu) shows the `stacked` full screen state on Now, Across the room and in dialogs.
- Mocks show notifications on [Now](../mocks/notifications/full-screen-toast/tablet.html), over [a dialog](../mocks/notifications/full-screen-toast/tablet-dialog.html) and on [Across the room](../mocks/notifications/full-screen-toast/tablet-glance.html).
- [Toast](../design-system/components/toast.html) describes the tablet stack.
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

While verifying [340](340-tablet-full-screen.md) and [341](341-tablet-desktop-mode.md), two browser refusals covered the controls on an 844 × 390 screen with the right rail and Largest text. The same happened in a dialog and Across the room. The original request was “tablet view needs a full-screen button available at all times”.

Checked the three states at eight viewport sizes from 320 × 640 to 1280 × 800, including 568 × 320 and 844 × 390, in both themes. All 48 combinations kept the controls reachable as each Dismiss button scrolled into view. The 485 mocks had no errors and 87 unrelated metadata warnings. All 138 design system pages and 79 contrast checks per theme passed.

The [browser tests](../../frontend/e2e/tablet-full-screen.spec.ts) first reproduced the overlap in all three views. A long job title also exposed a 5.5 px overlap at 568 × 320. The notification stack now leaves room for the heading and button. Each warning can be dismissed after rotation and the owner can retry Full screen while the warnings are visible.

All 75 browser checks for tablet mode, pairing, desktop full screen and the maximized graph passed, along with 857 frontend unit tests, the production build and `npm test`. Separate touch checks in Chromium and WebKit found no overlap across 23 viewport sizes, four views and both device roles (368 combinations).
