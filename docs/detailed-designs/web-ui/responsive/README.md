# Responsive layouts

## Overview

The factory page, job details, drawers and dialogs work from 320 px to 2560 px wide, as the Magic Patterns Factory screen and the mocks in `docs/mocks/pages/factory` and `docs/mocks/dialogs/` show, and the page itself never scrolls sideways. Each library component owns its own breakpoints; Playwright checks the real app in Chromium at each one.

- **breakpoint** — XS under 576 px, SM 576 px, MD 768 px, LG 992 px, XL 1200 px (`--layout-breakpoint-*` in `_tokens.scss`)
- **page-level scroll** — `document.documentElement.scrollWidth` larger than its `clientWidth`

## Description

- **Layout tokens** (`frontend/projects/components/src/styles/_tokens.scss`) — the breakpoints, and `--layout-columns`, `--layout-gutter` and `--layout-margin`, which grow at 768 px and 992 px. Media queries use `rem` because custom properties can't appear in them; each names the token it stands for.
- **`FactoryLayout`** (`tutti-factory-layout`) — one column: Computers, Jobs, Activity. From 992 px, Computers and Jobs side by side at 5:7, with Activity as a 14rem row under Jobs (AC1-AC3).
- **`TopBar`** — the lockup, Settings and New job stay; under 576 px New job collapses to an icon button with the accessible name "New job" (AC1).
- **`StatusTabs`** — under 576 px one line that scrolls sideways inside its bar; Magic Patterns wraps, the spec wins (AC1).
- **`JobList`** — under 576 px each row shows kind, title and time, with the status track on a second line and the computer hidden; from 576 px every column (AC1, AC2).
- **`ComputersTable`** — the CPU column from 768 px; name, status, slots and latency always (AC5).
- **`Dialog`** — fills the screen under 640 px; the large size (New job) also under 768 px (AC2).
- **`Drawer`** — full width under 768 px, at most 36rem (64rem wide) above; its body is the scroll container (AC6).
- **`JobDetail`** — show details beside the output and artifacts from 992 px. Stack them below that width (AC4). In the expanded prompt, preserve newlines with `white-space: pre-wrap`. Allow long paths to wrap within the disclosure (AC7).
- **`DescriptionList`** — the term column keeps its width while `minmax(0, 1fr)` gives the rest to the value. Apply `overflow-wrap: anywhere` to values including the result. Limit a branch to the available width with a fixed icon. Let the browser wrap text without inserting characters, shortening the stored value or hiding overflow (AC7).
- **Viewport tests** (`frontend/e2e/responsive.spec.ts`, `frontend/playwright.config.ts`) — `@playwright/test` starts `ng serve` on a port derived from the checkout's path, opens each URL at each width with reduced motion (so boxes are measured at rest), and answers `/api/*` with `stubApi` (`frontend/e2e/stub-api.ts`) from the unit-test fixtures. `npm run e2e` in `frontend/` installs Chromium if needed and runs them; `scripts/test.mjs` runs it as the "Browser (Playwright)" suite of `npm test`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-055`](../../../specs/L2.md#l2-055-responsive-layouts) | [`L1-018`](../../../specs/L1.md#l1-018-accessibility-and-responsive-design) | Every page works from 320 px to 2560 px without page-level horizontal scroll; AC1-AC6 per breakpoint. |

## Diagrams

### Components

Each library component carries its own breakpoints from the layout tokens.

![Components — Responsive layouts](diagrams/c4-component.png)

### Viewport test

Playwright serves the app, stubs the API and measures the page at each width.

![Viewport test — Responsive layouts](diagrams/sequence.png)

## Tests

| Test | Checks |
| --- | --- |
| `/jobs has no page-level horizontal scroll at <W> px` | 320, 375, 576, 768, 992, 1200, 1440, 2560 |
| `under 576 px the panels stack, …` | AC1 |
| `from 576 px rows show every column, …` | AC2 |
| `from 992 px Computers and Jobs are side by side, 5:7, …` | AC3 |
| `at 1280 / 960 px the job detail shows details and output …` | AC4 |
| Long JSON result, branch, expanded prompt and download in both themes | AC7, full text and no sideways scrolling from 320 to 2560 px |
| `at 700 / 800 px the Computers panel …` | AC5 |
| `at <W> px the drawer at <URL> fits the viewport …` | AC6 |

## Open items

- Only Chromium is tested; Firefox and WebKit can be added as Playwright projects.
- The welcome page is outside this slice; it has its own layout component (`WelcomeLayout`).
