# Tutti design system

Extracted from [docs/mocks](../mocks/README.md) on 2026-12-19. Open [index.html](index.html) locally in a browser; every page works from `file://`.

The system documents the single-page Tutti UI (factory page, its dialogs, drawer, toasts and banners) and the core set of components a growing product needs. Brand colour and the logo come from the Magic Patterns project *Tutti Peer Network Branding* (Signal `#E8432A`, Ink `#16151A`, Paper `#F6F3EE`, Night `#0E0D12`, Stone `#6F6A62`, Inter).

## Foundations

| Page | Covers |
|---|---|
| [Color](foundations/color.html) | Ramps, roles, both themes, every contrast pair |
| [Typography](foundations/typography.html) | Inter and the mono stack, the scale, roles |
| [Spacing](foundations/spacing.html) | The 4px scale and control heights |
| [Layout](foundations/layout.html) | Breakpoints, columns, gutters, margins, templates |
| [Elevation](foundations/elevation.html) | Shadows, surfaces and z-order |
| [Shape](foundations/shape.html) | Radii and border widths |
| [Motion](foundations/motion.html) | Durations, easings, reduced motion |
| [Iconography](foundations/iconography.html) | The stroke icon set and its rules |
| [Theming](foundations/theming.html) | Light, dark, token tiers, tokens.json |
| [Responsive](foundations/responsive.html) | Mobile-first behaviour per component |
| [Accessibility](foundations/accessibility.html) | The WCAG 2.2 AA commitments |
| [Content](foundations/content.html) | Voice, casing, numbers, microcopy |

## Components

| Component | Group | Variants | States | Source mocks |
|---|---|---|---|---|
| [Button](components/button.html) | Actions | primary, secondary, ghost, link, danger, quiet danger; icon-only; block; sm/md/lg | hover, focus, active, disabled, loading | 50 |
| [Button group](components/button-group.html) | Actions | segmented (phone board), joined group | off, hover, focus, on, disabled | core set (not in mocks yet) |
| [Link](components/link.html) | Actions | inline, external, stretched card title | hover, focus | 50 |
| [Menu](components/menu.html) | Actions | icons, shortcut, divider, danger item | hover, disabled, open | core set (not in mocks yet) |
| [Text field](components/text-field.html) | Inputs | text, password + show, number, search, addon; sm/md/lg | hover, focus, invalid, disabled, read-only | 43 |
| [Textarea](components/textarea.html) | Inputs | plain, with counter | focus, invalid, disabled, read-only | 8 |
| [Select](components/select.html) | Inputs | placeholder option, default value | focus, invalid, disabled | 8 |
| [Checkbox](components/checkbox.html) | Inputs | single, group, with description | hover, focus, checked, indeterminate, invalid, disabled | 8 |
| [Radio group](components/radio-group.html) | Inputs | vertical, horizontal | hover, focus, checked, invalid, disabled | core set (not in mocks yet) |
| [Switch](components/switch.html) | Inputs | label right/left, with description | off, focus, on, disabled | core set (not in mocks yet) |
| [Form field](components/form-field.html) | Inputs | required, optional, with help, with error | default, invalid, disabled | 16 |
| [Form layout](components/form-layout.html) | Inputs | one column, form row 2/3, error summary, actions | submitting, failed | 8 |
| [Tag input](components/tag-input.html) | Inputs | with help | empty, invalid | 14 |
| [Top bar](components/top-bar.html) | Navigation | member, welcome, offline | sticky | 50 |
| [Sidebar navigation](components/sidebar-navigation.html) | Navigation | grouped, icons, counts | hover, focus, current | core set (not in mocks yet) |
| [Tabs](components/tabs.html) | Navigation | underline, with count | hover, focus, selected, disabled | core set (not in mocks yet) |
| [Breadcrumb](components/breadcrumb.html) | Navigation | full, collapsed | hover, focus, current | core set (not in mocks yet) |
| [Pagination](components/pagination.html) | Navigation | numbered, load more | focus, current, disabled | 1 |
| [Skip link](components/skip-link.html) | Navigation | — | focused | 50 |
| [Card](components/card.html) | Containers and overlays | default, interactive, selected, flush, well | hover, selected | 17 |
| [Dialog](components/dialog.html) | Containers and overlays | form, destructive confirm, consent; sm/md/lg | open, busy, invalid, failed | 20 |
| [Drawer](components/drawer.html) | Containers and overlays | wide (job detail), left | busy | 10 |
| [Tooltip](components/tooltip.html) | Containers and overlays | text, with shortcut | visible | 41 |
| [Divider](components/divider.html) | Containers and overlays | horizontal, vertical | — | core set (not in mocks yet) |
| [Layout primitives](components/layout.html) | Containers and overlays | container, stack, cluster, grid, page header, section head | — | 41 |
| [Table](components/table.html) | Data display | sortable, numeric, row actions | hover, selected, loading, empty | core set (not in mocks yet) |
| [List](components/list.html) | Data display | two-line with avatar, interactive | hover, focus | 9 |
| [Description list](components/description-list.html) | Data display | horizontal, stacked | — | 10 |
| [Avatar](components/avatar.html) | Data display | initials, icon, group; sm/md/lg | — | core set (not in mocks yet) |
| [Badge](components/badge.html) | Data display | neutral, info, success, warning, danger, solid, count | — | 39 |
| [Chip](components/chip.html) | Data display | filter, input, static | hover, focus, selected | 39 |
| [Code block and output](components/code-block.html) | Data display | inline, output log, join code well | streaming, scrolled up, copied | 15 |
| [Toast](components/toast.html) | Feedback | info, success, warning, danger, with action | stacked, leaving | 20 |
| [Alert and banner](components/alert.html) | Feedback | inline ×4 tones, mesh banner | persistent, dismissible, updating | 16 |
| [Inline message](components/inline-message.html) | Feedback | progress, success, danger, field error, field help | — | 6 |
| [Progress bar](components/progress.html) | Feedback | determinate, indeterminate, success, danger, slim | — | 37 |
| [Spinner](components/spinner.html) | Feedback | alone, inline; sm/lg | — | 9 |
| [Skeleton](components/skeleton.html) | Feedback | text, title, circle, rect, job card | — | 1 |
| [Empty state](components/empty-state.html) | Feedback | first run, no results, error; full/compact | — | 3 |
| [Error page](components/error-page.html) | Feedback | offline, service unreachable | — | 1 |
| [Brand lockup](components/brand-lockup.html) | Tutti | lockup, mark, on canvas; 28/64px | — | 50 |
| [Node pill](components/node-pill.html) | Tutti | accepting, paused, connecting, offline | — | 41 |
| [Peer card](components/peer-card.html) | Tutti | self, idle, busy, paused, not responding, offline, incompatible | — | 40 |
| [Slot meter](components/slot-meter.html) | Tutti | 1–8 slots | — | 39 |
| [Job card](components/job-card.html) | Tutti | blocked, queued, running, succeeded, failed; high priority | hover, focus | 38 |
| [Job board](components/job-board.html) | Tutti | 4 columns, phone single column | loading, empty, no results, long | 38 |
| [Toolbar](components/toolbar.html) | Tutti | search + filter chips | active filter | 39 |

## Patterns

| Pattern | Covers |
|---|---|
| [Forms](patterns/forms.html) | Layout, validation timing, submit and failure states |
| [Feedback and loading](patterns/feedback-and-loading.html) | Which feedback for which event; skeleton vs spinner |
| [Empty and error states](patterns/empty-and-error-states.html) | First run, no results, offline, failures |
| [Navigation and page structure](patterns/navigation.html) | The single-page shell and how overlays stack on it |
| [Dialogs and overlays](patterns/dialogs-and-overlays.html) | Dialog vs drawer vs menu vs page |
| [Data tables and lists](patterns/data-tables-and-lists.html) | Board columns, lists, density, limits |
| [Notifications](patterns/notifications.html) | Toast vs mesh banner; priority and persistence |
| [Content and tone](patterns/content-and-tone.html) | Voice, verbs, numbers, error formula |

## Tokens

- [`tokens/tokens.css`](tokens/tokens.css) — the source of truth: primitives (`--palette-*`, sizes, the space scale), semantic tokens (`--color-*`, `--text-*`, `--shadow-*`, `--duration-*`, `--z-*`, `--layout-*`), light and dark themes, reduced-motion, more-contrast and forced-colours overrides.
- [`tokens/tokens.json`](tokens/tokens.json) — DTCG export generated from `tokens.css` (`tokens_to_json.py`). Do not edit by hand.
- [`tokens/contrast-pairs.json`](tokens/contrast-pairs.json) — every foreground/background pair the components rely on, checked in both themes.
- [`assets/components.css`](assets/components.css) — the product stylesheet. Token-driven, no raw colours, real pseudo-class states plus `data-state` hooks for documentation.
- [`assets/ds.css`](assets/ds.css), [`assets/ds.js`](assets/ds.js) — documentation chrome only (theme toggle, live token values and contrast ratios).

## Drift found in the mocks

| Mock | Issue | Resolution |
|---|---|---|
| all mocks (`assets/ui.css`) | Responsive breakpoints at 40rem and 64rem; the specs (L2-055) define SM 576px and LG 992px | Breakpoint tokens and all media queries moved to 36rem / 48rem / 62rem / 75rem |
| all mocks (`assets/ui.css`) | Tab underline radius `2px 2px 0 0`, a raw value | `--radius-xs` |
| notifications/job-toast/* | Toast icons and close button coloured with palette primitives plus a dark-theme override block | New semantic tokens `--color-inverse-{info,success,warning,danger}-icon`; override removed |
| dialogs/new-job/*, dialogs/node-settings/* | Inline `style="--layout-columns: 2/3"` on `.grid` for side-by-side fields; no phone collapse | `.form-row`, `.form-row--3`, `.form-row__wide` |
| dialogs/new-job/*, dialogs/node-settings/* | Inline `flex: 1; min-width` on the capability text input | `.tag-input` |
| dialogs/node-settings/* | *Leave factory* as a ghost button with an inline danger colour | `.btn--danger-quiet` |
| pages/factory/edge | Online count excluded a not-responding peer; long and right-to-left names broke mid-word | Fixed in the mocks before extraction; documented on the peer-card page |
| all | Brand Signal red and danger red are close in hue | Danger is always paired with an icon and a word; brand red is never used for errors or text |
| dialogs/*, drawers | Header title wrapper uses inline `style="flex: 1;"` | Remaining drift: harmless, left in the mocks; the dialog and drawer pages use `.dialog__title` without it |
| pages/factory/* | Specs L2-035 to L2-040 describe routes; the MVP mocks are one page with overlays | Open question, recorded on the navigation pattern |

## Verification

Run on 2026-12-19 after the mocks were pointed at this system:

| Check | Result |
|---|---|
| `check_design_system.py docs/design-system` | 68 pages (12 foundations, 47 components, 8 patterns, index), 0 errors, 0 warnings |
| `check_contrast.py tokens/tokens.css` | 134 pairs passed in both themes, 0 failed, 0 unresolved |
| `tokens_to_json.py tokens/tokens.css` | 269 tokens written to `tokens.json` |
| Horizontal overflow at 360 px (Playwright) | 0 elements on all 68 pages |
| Screenshots | index, button, dialog, color, peer-card, toast at 360 and 1280 px, light and dark; reviewed |
| `check_mocks.py docs/mocks` (mocks now link `tokens/tokens.css` and `assets/components.css`) | 11 screens, 50 mocks, 0 errors, 0 warnings |
| Mock screenshots | new-job (default, invalid) and settings at 360 and 1280 px, light and dark; render as before |


## Changelog

- 2026-12-19: first extraction from the mocks.
- 2026-12-19: merged with `main`. This system replaces the starter `tokens.css` and `components.css` that the Issues Viewer used; `.segmented` is now visible by default and the phone-only board switcher is `.segmented--board`; the viewer uses `.input` and `.choice`. Requirement IDs cited here were renumbered (L1 +1, L2 +3) to follow the Issues Viewer requirements.
