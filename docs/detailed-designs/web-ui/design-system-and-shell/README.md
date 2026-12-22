# Design system and app shell

## Overview

The web UI implements the Magic Patterns design system from the file **Tutti Peer Network Branding** (designs "Tutti App" and "Tutti Logo"). Magic Patterns decides look and layout; the specs decide behaviour. This slice brings that design system into Angular as the `@tutti/components` library and builds the app shell around it: the Factory header with the Tutti lockup, the factory name, **Settings**, the theme toggle and **New job**.

- **design tokens** — the CSS custom properties in `docs/design-system/tokens/tokens.css` (`--color-*`, `--font-*`, `--space-*`, `--radius-*`, `--duration-*`, ...), the single source of colour, type, space, shape and motion
- **component library** — the Angular library project `components` in `frontend/projects/components`, published to the app as `@tutti/components` through a `tsconfig.json` path mapping
- **app shell** — the `App` component of `tutti`: the header above a `<main>` that holds the router outlet
- **theme** — `dark` or `light`; dark is the default, the OS preference applies when nothing is chosen, and the choice is stored on this computer

## Description

- **Token flow** — `frontend/scripts/sync-tokens.mjs` copies `docs/design-system/tokens/tokens.css` into `frontend/projects/components/src/styles/_tokens.scss` with a "generated" header. `npm run sync:tokens` writes it; `npm test` in `frontend/` first runs the script with `--check` and fails when the copy has drifted. The design system, the HTML mocks, the Issues Viewer and the Angular UI therefore share one set of custom properties. Nobody edits `_tokens.scss` by hand.
- **Global styles** — `projects/components/src/styles/tutti.scss` uses `_tokens.scss`, `_fonts.scss` and `_base.scss`. `_fonts.scss` registers Inter (variable, 100–900) and JetBrains Mono (400, 500) under the family names the tokens use, self-hosted from `@fontsource-variable/inter` and `@fontsource/jetbrains-mono`, because the node's Content-Security-Policy only allows `'self'` and a factory may have no internet. `_base.scss` sets the canvas colours, Inter at 14px, a 2px Signal `:focus-visible` ring with a 2px offset, `.visually-hidden`, and turns animations and transitions off under `prefers-reduced-motion: reduce`. The app lists `tutti.scss` first in its `styles` in `angular.json`; the library build copies `src/styles/*.scss` into `dist/components/styles`.
- **Components** — each in its own folder under `projects/components/src/lib/` with separate `.ts`, `.html`, `.scss` and `.spec.ts` files, exported from `src/public-api.ts`:
  - **`Mark`** (`tutti-mark`) — five Signal nodes on one ring, `role="img"`, named "Tutti"; optional `size` in pixels. Geometry in `lib/brand/ring.ts`.
  - **`Lockup`** (`tutti-lockup`) — mark and wordmark in one SVG named "Tutti", 24px tall by default. Ring and letters use `--color-brand-ink`, nodes and the i-dot `--color-brand`, and the node halo `--color-bg-canvas`, so the logo follows the theme without fixed fills.
  - **`Icon`** (`tutti-icon`) — the Lucide icons the Magic Patterns screens use (`plus`, `settings`, `sun`, `moon`, `wifi`, `wifi-off`, `loader`), `aria-hidden`, drawn in `currentColor`.
  - **`Button`** (`button[tutti-button]`) — applied to a native `<button>`; `variant` `primary | secondary | ghost | danger`, `size` `sm | md`, `type` (default `button`), `disabled` and `busy`. Busy replaces the leading icon with a spinner, sets `aria-busy="true"` and disables the button. 36px tall, 8px radius, 14px semibold; primary and danger fill with `--color-accent`.
  - **`IconButton`** (`button[tutti-icon-button]`) — 36×36 icon-only button; the required `label` becomes its `aria-label` and `title`.
  - **`ThemeService`** — root service holding the theme signal. With nothing stored it reads `prefers-color-scheme: light`, otherwise dark. `set` and `toggle` write `data-theme` on `<html>` and the `tutti-theme` key in `localStorage`; a stored choice is applied when the service starts.
  - **`ThemeToggle`** (`tutti-theme-toggle`) — an `IconButton` showing a sun in dark ("Switch to light theme") and a moon in light ("Switch to dark theme").
- **App shell** — `projects/tutti/src/app/app.{ts,html,scss}`: a skip link, then `header.app-header` laid out as in the Magic Patterns Factory screen (wrapping row, 12px/20px gaps, 1px bottom line, 16px side padding growing to 24px), holding the lockup, a 1px divider, the factory name, and the actions Settings, theme toggle and New job (primary, with a plus icon). `main#main` holds the router outlet. The factory name is a placeholder ("Factory"), and Settings and New job have no action yet: the name, Wi-Fi, sync pill, settings drawer and New job dialog arrive with their own slices.
- **Rules** — no inline `template:` or `styles:`; class names are BEM (`app-header__actions`, `button--primary`) on design tokens; no utility-class frameworks. The workspace's component schematics default to SCSS and both projects set `inlineStyleLanguage: scss`.

### Supporting text

Use the existing optional description and help inputs. Omit the input when its text would repeat a heading or label. Dialog keeps its title as the accessible name. FormField associates errors with their controls even when there is no help text. Leave no empty caption or extra gap.

New job keeps title source status, keyboard instructions for tags and dependency conditions. Factory setup keeps the naming constraint and join code location. Settings keeps browser scope, pause behaviour and agent selection. Clients and Network keep individual token states, one-time token warnings and certificate verification instructions.

![Choosing supporting text](diagrams/supporting-text.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-089](../../../specs/L2.md#l2-089-concise-interface-copy) | [L1-012](../../../specs/L1.md#l1-012-web-user-interface) | Omit redundant captions and retain actionable instructions, status and accessible errors. |
| [`L2-036`](../../../specs/L2.md#l2-036-factory-page-and-jobs-list) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | The factory header shows the Tutti lockup, the factory name, Settings, the theme toggle and New job. This slice delivers the header frame; the factory name, Wi-Fi and sync pill follow with the factory data. |
| [`L2-056`](../../../specs/L2.md#l2-056-accessibility) | [`L1-018`](../../../specs/L1.md#l1-018-accessibility-and-responsive-design) | Dark is the default look, the theme follows `prefers-color-scheme`, and the header's theme toggle overrides it and is remembered on this computer (AC6). Focus is always visible and reduced motion turns animation off (AC2, AC4). |

## Tests

- `projects/components/src/lib/*/*.spec.ts` — the mark and lockup are images named "Tutti" drawn in theme colours; buttons are native `type="button"` with BEM variant and size classes; busy sets `aria-busy`, disables and shows a spinner; icon buttons take their name from `label`; the theme toggle defaults to dark, follows an OS preference for light, flips `data-theme` and stores it, and keeps the choice after a reload.
- `projects/tutti/src/app/app.spec.ts` — the header holds the lockup, the factory name, then Settings, the theme toggle and New job in that order, and `main#main` holds the router outlet.
- `projects/tutti/src/app/component-library.spec.ts` — the app imports the library by its package name.

## Component library coverage

Every component defined in `docs/design-system/components/` has an Angular component in `@tutti/components`. Each lives in its own folder under `frontend/projects/components/src/lib/` with `.ts`, `.html`, `.scss` and `.spec.ts`, uses the same BEM blocks as `components.css`, and is exported through one file per group:

| Group (export file) | Components |
| --- | --- |
| Actions (`public-actions.ts`) | button, icon-button, button-group, link, badge, chip, avatar, divider, spinner, progress, skeleton, tooltip, mark, lockup, theme-toggle |
| Forms (`public-forms.ts`) | form, form-row, form-actions, form-field, text-field, textarea, select, checkbox, radio-group, switch, segmented-control, tag-input, toggle-tags, consent-list, setting-row, agent-check, join-code |
| Feedback (`public-feedback.ts`) | dialog, dialog-text, drawer, drawer-section, toast, toast-region and `ToastService`, banner, alert, inline-message, menu, empty-state, error-page, code-block, inline-code, output-log |
| Navigation (`public-navigation.ts`) | app-frame, layout (`FactoryLayout`), panel, top-bar, skip-link, sidebar-navigation, breadcrumb, pagination, tabs, status-tabs, toolbar, card, choice-cards, nearby-factories |
| Data (`public-data.ts`) | kind-tag, priority-tag, status-dot, status-label, status-track, meter, slots, latency, sync-pill, table, list, list-item, description-list, fact, network-ring, computers-table, job-list, activity-feed |

Icons come from a typed registry (`lib/icon/icons/`), one file per group. Domain components (job list, computers table, network ring, activity feed) take plain input models declared next to them and emit outputs; they never read stores or call the API. The app composes pages from them and owns data, routing and timers. Form controls expose `value`/`checked` models and work with `[(value)]` and signal forms; they do not implement `ControlValueAccessor`.

When a component is added to the design system, add its Angular component here in the same change.

## Numeric entry

[Issue 213](../../../issues/213-cupola-numeric-field.md) implements [L2-213](../../../specs/L2.md#l2-213-numeric-form-entry), L2-055 and L2-056. The [catalog example](../../../design-system/components/number-field.html) uses the same control box as TextField. NumberField claims its containing FormField label and reads its description and error signals. Form can therefore focus the native input on invalid submission.

![Number entry sequence](diagrams/number-entry.png)

Use a native number input with unrestricted decimal step. Check badInput before testing for an empty value because browsers can expose an unfinished sign as an empty string. Emit the parse flag separately so the host can display an error and prevent saving. Only commit finite values or an intentional clear. Avoid rewriting equivalent input during editing so a trailing decimal point survives. The host owns range validation and persistence. No API or storage changes.

The [consumer fixture](../../../../frontend/projects/tutti/src/app/number-field.spec.ts) checks model and feedback transitions through the public package.

## Local field choices

[L2-214](../../../specs/L2.md#l2-214-local-field-choices) extends the public forms barrel. FormField supplies label identity, descriptions and invalid state. SuggestionField associates a unique native datalist with the input so cancellation never commits a highlighted choice. LocalDateTime binds the native local string directly. FileField leaves selection with the browser and emits only the first basename or null on change. No network, persistence or timezone service participates.

DestinationPicker projects immutable host nodes into ObjectTree rows. Each level resolves by sibling ID, preserving duplicate IDs in different branches. Append the reason to blocked labels. On activation validate against the current roots and restore the previous selection for blocked or stale paths. Expansion stays independent. Refresh loaded branches on root replacement. Hosts own authorization and reset obsolete paths. See the [consumer fixture](../../../../frontend/projects/tutti/src/app/local-fields.spec.host.html).

![Local field interactions](diagrams/local-fields.png)

## Range sliders and palette swatches

[Issue 215](../../../issues/215-cupola-visual-controls.md) implements [L2-215](../../../specs/L2.md#l2-215-range-sliders-and-palette-swatches), L2-055 and L2-056. `RangeSlider` (`tutti-range-slider`) wraps a native range input with optional `FormField` integration, tabular mono value readout with unit, min/max bounds and a Reset action restoring `defaultValue` (disabled when already at default or disabled). `SwatchPicker` (`tutti-swatch-picker`) implements a WAI-ARIA `radiogroup` over a host-supplied constrained `PaletteSwatch[]` list (or `TUTTI_PALETTE_SWATCHES`), displaying the selected swatch name in text, using roving `tabindex` and arrow/Home/End keyboard navigation that skips disabled swatches, and rendering a high-contrast mark plus focus ring. Existing `Menu`, `IconButton`, `Tooltip`, `RadioGroup` and `SegmentedControl` controls remain unchanged.

![Visual controls interactions](diagrams/visual-controls.png)
