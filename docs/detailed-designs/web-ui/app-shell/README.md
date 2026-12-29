# App shell, tokens and theming

## Overview

The factory page is the only page of the Tutti UI. This slice puts its frame on screen in Angular, after the Magic Patterns "Tutti App" Factory screen: a top bar with the brand lockup, the factory name and the page's actions, and a grid of three regions (Computers, Jobs, Activity) that later slices fill. It wires the design system's tokens and component styles into the build, makes the theme follow the operating system until the person picks one, and gives keyboard users a skip link to the content.

- **app frame** — the top bar plus the three-region grid, `.app-frame` and `.factory` in the design system
- **region** — one of Computers, Jobs or Activity: a `section` with a heading and a scrolling body
- **explicit theme** — a theme the person chose with the toggle, stored under `tutti-theme` in localStorage

## Description

**Desktop headers (L2-055 AC8)** use sticky positioning from 62rem on the TopBar host and the page, settings and editor bars. The existing fixed-height screens retain internal scrolling. The opaque canvas and sticky layer sit below dropdowns and dialogs. Reserve scroll padding for keyboard navigation on long documents.

- **Styles** — `angular.json` lists `docs/design-system/tokens/tokens.css` and `docs/design-system/assets/components.css` before `src/styles.scss`, so the app and the mocks share one stylesheet. Components use BEM classes from the design system and keep only layout glue in their own `.scss`. New components default to SCSS and OnPush through the workspace schematics.
- **`Theme`** (`src/app/core/theme.ts`) — a root service. It reads `matchMedia('(prefers-color-scheme: dark)')` into a `system` signal and listens for changes; `chosen` holds the explicit theme from localStorage, if any. `current = chosen ?? system`, and an effect writes it to `<html data-theme>`, which `tokens.css` reads. `toggle()` stores the opposite of the current theme.
- **`NodeInfoStore`** (`src/app/core/node-info.ts`) — loads `GET /api/node` and exposes `state` (`loading`, `ready`, `error`) and the node. The frame shows the node's name as the page `h1` until factories exist (slice 044).
- **Components** — `App` composes `SkipLink`, `TopBar` and `FactoryLayout`, each in its own folder with `.ts`, `.html` and `.scss`. `TopBar` renders the lockup (`BrandLockup`), the title, the Wi-Fi network from `GET /api/health` (`mesh.wifi`, L2-036 AC9, or "No network" when isolated), the sync pill (projected by `App` as `tutti-sync-pill`: the multicast `group` from `GET /api/health` with the online peers from `PeersStore`, or `isolated · jobs run here` with "No network" when the mesh is isolated; L2-036 AC8), the settings button, the theme toggle (labelled with what it will do) and New job, and emits `newJob` and `settings`. `FactoryLayout` projects region content through the `[network]`, `[jobs]` and `[activity]` slots.
- **States** — while loading, `main` has `aria-busy="true"` and the regions show skeletons. On error, one `role="alert"` notice spans the grid with Try again, which reloads. When ready, the regions render (empty until 023 and later slices fill them).
- **Skip link** — the first focusable element. Its click handler focuses `main#main` (`tabindex="-1"`) so focus moves even where the browser only scrolls to the fragment.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-056`](../../../../docs/specs/L2.md#l2-056-accessibility) | [`L1-018`](../../../../docs/specs/L1.md#l1-018-accessibility-and-responsive-design) | The UI meets WCAG 2.2 AA in light and dark themes (the theme follows `prefers-color-scheme` and can be overridden). |

## Diagrams

### Desktop scrolling

![Desktop header](diagrams/header.png)

### System context

The person uses the UI in a browser on their own computer; the OS supplies the colour-scheme preference.

![System context — App shell, tokens and theming](diagrams/c4-context.png)

### Containers

The design system's CSS is bundled into the app build.

![Containers — App shell, tokens and theming](diagrams/c4-container.png)

### Components

App composes the shell components; Theme and NodeInfoStore hold state in signals.

![Components — App shell, tokens and theming](diagrams/c4-component.png)

### Classes

Signals carry the theme and the load state.

![Classes — App shell, tokens and theming](diagrams/class.png)

### Theme follows the OS, then the toggle

An explicit choice wins over later OS changes and survives a reload.

![Theme follows the OS, then the toggle — App shell, tokens and theming](diagrams/sequence.png)

## Notes

- The Magic Patterns design defaults to dark; L2-056 says the theme follows the OS, so the spec wins on behaviour and the toggle provides the override.
- The regions' content in the mocks (peer cards, the four-column board) is still the older layout; slices 023 and later replace it with the Magic Patterns jobs list, network ring and activity feed.
