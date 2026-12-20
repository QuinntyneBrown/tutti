# Accessibility audit

## Overview

Every state of the factory page, its drawers and dialogs, and the welcome page pass axe-core with no serious or critical violations in both themes; the jobs list, the New job dialog and the job detail drawer work from the keyboard alone with visible focus and trapped, returned focus; and with reduced motion nothing animates. Playwright runs these checks against the real app in Chromium on every `npm test`.

- **serious or critical** — the two highest axe impact levels; L2-056 AC1 rules them out
- **visible focus** — an outline or box shadow on the focused element, or an outline drawn by a close wrapper through `:focus-within`

## Description

- **Audit** (`frontend/e2e/accessibility.spec.ts`) — for each state (the job board, the empty board, the job detail drawer, the settings drawer, the New job dialog, the welcome page) in the dark and the light theme (`emulateMedia({ colorScheme })`), loads the page with `stubApi`, waits for the state's landmark and runs `AxeBuilder` with the WCAG 2.0, 2.1 and 2.2 A and AA tags. axe's `color-contrast` rule covers AC5 (4.5:1 text, 3:1 large text).
- **Keyboard journeys** — Tab reaches the skip link first and Enter moves focus to `main`; Tab reaches New job, Enter opens the dialog, focus moves in, 40 presses of Tab stay inside with a visible ring each time, Escape closes and focus returns to New job; Tab reaches a job row, Enter opens its drawer, focus stays inside, Escape returns to `/jobs` with focus back on the row; the status tabs move with the arrow keys.
- **Reduced motion** — with `prefers-reduced-motion: reduce`, no animation on the job detail page (running status, pulses, drawer entrance) lasts longer than one frame; `_base.scss` cuts every animation and transition to 0.01 ms.
- **Findings fixed**
  - `label-content-name-mismatch` (WCAG 2.5.3) — `NetworkRing` nodes were labelled "Ada's MacBook Pro, this computer, running 1" while showing "this computer · running 1". The label is now the visible name and status line in order ("Ada's MacBook Pro, this computer · running 1"), and a space separates the two SVG texts.
  - `scrollable-region-focusable` (WCAG 2.1.1) — the Activity feed scrolls but holds nothing focusable. `Panel` gained `keyboardScroll`: the scroll area becomes a `region` named by the panel title with `tabindex="0"` and an inset focus ring. The Activity panel sets it.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-056`](../../../specs/L2.md#l2-056-accessibility) | [`L1-018`](../../../specs/L1.md#l1-018-accessibility-and-responsive-design) | AC1 no serious or critical axe violations in either theme; AC2 keyboard-only use with visible focus and trapped, returned focus; AC4 no animation under reduced motion; AC5 contrast 4.5:1 and 3:1. |

## Diagrams

### Components

The audit drives the real app through Playwright and hands the DOM to axe.

![Components — Accessibility audit](diagrams/c4-component.png)

### One audited state

Each state is loaded in a theme, waited for and analysed.

![Audit — one state in one theme](diagrams/sequence.png)

## Open items

- Screen-reader output is not tested automatically; AC3 (announcements) is covered by unit tests in [job toasts](../job-toasts/README.md).
- Segmented controls give each option its own Tab stop; a roving tabindex would shorten the New job dialog's tab order.
