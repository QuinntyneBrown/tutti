# Flexible panes, tabs and safe linked views — Detailed design

## Purpose

Implements [L2-229](../../../specs/L2.md#l2-229-flexible-panes-hosted-tabs-and-safe-linked-views) for [Issue 229](../../../issues/229-cupola-layouts.md) under Epic 212.

## Architecture

![Flexible layouts overview](diagrams/flexible-layouts.png)

- `url-policy.ts`: exports `validateSafeUrl(url)` accepting only well-formed `https:` and `http:` URLs and rejecting blank, malformed, `javascript:`, `data:`, `vbscript:` and `file:` schemes with a descriptive reason.
- `FlexibleLayoutView` (`tutti-flexible-layout-view`): renders ordered row/column containers separated by keyboard- and pointer-operable splitters (`role="separator"`, `ArrowLeft`/`ArrowRight`/`ArrowUp`/`ArrowDown` stepping by 5%, bounded between 15% and 85%). Supports frame selection, container removal, saved frame accents and emitting immutable `FlexibleLayoutConfig` snapshots for host persistence.
- `WebPageView` (`tutti-web-page-view`): enforces `validateSafeUrl` before creating an `<iframe>`, applies strict `sandbox` and `referrerpolicy="no-referrer"`, never grants `allow-top-navigation`, and renders an isolated inline error/retry panel if an embed fails so surrounding panes remain responsive.
- `LinkOptionsInspectorView` (`tutti-link-options-inspector-view`): configures link label, URL, display format (`link` or `button`) and new-tab preference, rejecting invalid/unsafe URLs inline and previewing valid targets through unchanged Tutti `Link` and `Button`.
- Skipped equivalents: Cupola `tabs-view` and `hyperlink-view` stay skipped; hosts compose unchanged Tutti `Tabs`, `Link` and `Button`.

## Verification

- Acceptance test: `frontend/projects/tutti/src/app/flexible-layouts.spec.ts` exercises all exports alongside unchanged `Tabs`, `Link` and `Button` through `@tutti/components`.
