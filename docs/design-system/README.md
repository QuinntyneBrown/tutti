# Tutti design system

[Execution placement](patterns/forms.html#local-only) (`Run on`: **Default**, **Locally**, **Externally**, **By computer name**) uses the existing Segmented control, Form field help and read-only text (277, 431). No token changes.

Implements the Magic Patterns design **Tutti App** from the file *Tutti Peer Network Branding* (theme, `shared/tutti/ui.tsx` primitives, `shared/tutti/data.ts` copy, the Factory and Welcome screens, and the Tutti Logo sheet). Open [index.html](index.html) locally in a browser; every page works from `file://` (fonts load from Google Fonts and fall back to system fonts offline).

The specs decide behaviour; Magic Patterns decides look and layout. Colours: Night `#0E0D12`, Paper `#F6F3EE`, Ink `#16151A`, Stone `#6F6A62`, Signal `#E8432A`, Signal strong `#C9381F`. Type: Inter and JetBrains Mono. Dark is the default theme.

## Foundations

| Page | Covers |
|---|---|
| [Color](foundations/color.html) | Night, Paper, Ink, Signal; roles in both themes; status colours |
| [Typography](foundations/typography.html) | Inter for words, JetBrains Mono for machine facts |
| [Spacing](foundations/spacing.html) | The 4px scale and control heights |
| [Layout](foundations/layout.html) | Breakpoints, the 5:7 factory grid, 1px panel lines |
| [Elevation](foundations/elevation.html) | Flat surfaces, three shadows, z-order |
| [Shape](foundations/shape.html) | Radii 4/6/8/12, control heights 28/32/36 |
| [Motion](foundations/motion.html) | One ease, 150/200/220 ms, reduced motion |
| [Iconography](foundations/iconography.html) | Lucide-style 2px stroke icons at 16px |
| [Theming](foundations/theming.html) | Dark by default, light by OS or toggle |
| [Responsive](foundations/responsive.html) | What changes at 576, 640, 768, 992 and 1200 px |
| [Accessibility](foundations/accessibility.html) | The WCAG 2.2 AA commitments |
| [Content](foundations/content.html) | Voice, casing, numbers, microcopy |

## Components

### Actions

| Component | What it is | Variants | States |
|---|---|---|---|
| [Button](components/button.html) | Buttons start an action | primary, secondary, ghost, danger, quiet danger, icon, pill, link; sm/md | hover, focus, active, disabled, busy |
| [Button group](components/button-group.html) | Joined buttons for one choice among a few | joined group | off, hover, focus, on, disabled |
| [Segmented control](components/segmented-control.html) | One-of-few choice: priority, attempts, slots | text, mono | hover, focus, selected, disabled |
| [Theme toggle](components/theme-toggle.html) | Sun/moon icon button that switches dark and light | dark, light | hover, focus |
| [Full screen toggle](components/full-screen-toggle.html) | Enter or leave full screen | standard header, tablet mode | off, on, hover, focus |
| [Maximizable](components/maximizable.html) | A panel that can cover the window and return to its place | in place, maximized | off, on |
| [Link](components/link.html) | Inline links and text actions | inline, external, text action | hover, focus |
| [Menu](components/menu.html) | A list of actions behind a button | icons, shortcut, divider, danger item | hover, disabled, open |

### Inputs

| Component | What it is | Variants | States |
|---|---|---|---|
| [Suggestion field](components/suggestion-field.html) | Local choices | Suggestion field | free text, suggested |
| [Local date and time](components/local-date-time.html) | Local choices | Local date and time | set, cleared |
| [File field](components/file-field.html) | Local choices | File field | selected, empty |
| [Destination picker](components/destination-picker.html) | Local choices | Destination picker | eligible, blocked |
| [Range slider](components/range-slider.html) | Bounded numeric adjustment with reset | with bounds, unit, reset | modified, at default, focus, disabled |
| [Swatch picker](components/swatch-picker.html) | Named constrained colour palette | fixed palette, with clear | selected, unselected, focus, disabled |
| [Number field](components/number-field.html) | Optional numeric quantities | signed decimals | zero, empty, invalid, focus |
| [Text field](components/text-field.html) | Single-line text, mono for machine values | text, mono, search 32px; sm/md | hover, focus, invalid, disabled |
| [Textarea](components/textarea.html) | Multi-line text: the prompt and the join code | plain, mono, with counter | focus, invalid, disabled |
| [Select](components/select.html) | Native select, used for the computer filter | default, sm mono | focus, invalid, disabled |
| [Checkbox](components/checkbox.html) | Independent on/off choices in a list | single, group, with description | hover, focus, checked, indeterminate, invalid, disabled |
| [Radio group](components/radio-group.html) | One choice among a few, stacked | vertical, horizontal | hover, focus, checked, invalid, disabled |
| [Switch](components/switch.html) | An instant on/off setting | button role=switch, checkbox | off, on, focus, disabled |
| [Form field](components/form-field.html) | Label, control, help or error | required, optional, with help, with error | default, invalid, disabled |
| [Form layout](components/form-layout.html) | Fields in a dialog: rows, gaps, actions | one column, form rows | submitting, failed |
| [Tag input](components/tag-input.html) | Capabilities and labels as removable mono tags | with help, with warning | empty, focus, disabled |
| [SelectionInspector](components/inspector.html) | Inspect and annotate an item | [Workspace](patterns/navigation.html#inspector) | empty, reading, image, saving, rejected |
| [SplitWorkspace and StatusStrip](components/workspace.html) | Size panes and read ordered entries | [Workspace](patterns/navigation.html#workspace) | wide, stacked, resized, empty |
| [Dashboard canvas](components/dashboard-canvas.html) | Arrange embedded views | [Dashboard editing](patterns/navigation.html#dashboard-canvas) | saved, selected, draft, unavailable, empty |
| [Object browser](components/object-browser.html) | Browse folders and preview a selection | [Folder layouts](patterns/navigation.html#object-browser) | cards, list, loading, empty, retry, preview, fallback |
| [Object tree, Selectable and Splitter](components/object-tree.html) | Navigate paths and resize the pane | [Tree pane](patterns/navigation.html#object-tree) | selected, loading, empty, retry, actions, resizing |
| [NotebookView](components/notebook-view.html) | Record notes and inspect snapshots. | [Capture](patterns/notebook.html) | See states in example |
| [TimeConductor](components/time-conductor.html) | Choose a live reading or apply a fixed interval. | [Time](patterns/dashboard-time.html) | See states in example |
| [ClockView](components/clock-view.html) | Show the same instant in two time zones. | [Time](patterns/dashboard-time.html) | See states in example |
| [TimerView](components/timer-view.html) | Measure elapsed time or count down a duration. | [Time](patterns/dashboard-time.html) | See states in example |
| [Workspace search](components/workspace-search.html) | Open one object or its annotation | [Search results](patterns/data-tables-and-lists.html#workspace-search) | empty, pending, active, failed, no matches, dismissed |
| [Job picker](components/job-picker.html) | Pick the jobs or whole workflows a new job or workflow runs after, by title | open list (jobs &amp; workflows), no matches | empty, picked, invalid, disabled |

### Navigation

| Component | What it is | Variants | States |
|---|---|---|---|
| [Top bar](components/top-bar.html) | The factory header: lockup, factory, sync, actions | in sync, looking, isolated, welcome | responsive |
| [Sync pill](components/sync-pill.html) | Multicast group and how many peers are in sync | in sync, looking, isolated | live pulse |
| [Status tabs](components/status-tabs.html) | All · Blocked · Queued · Running · Done with counts | with counts, loading | hover, focus, selected |
| [Sidebar navigation](components/sidebar-navigation.html) | Vertical navigation for docs and tools | grouped, icons | hover, focus, current |
| [Tablet layout](components/touch-layout.html) | Five places, Full screen, and Desktop and Terminal buttons on the host | side left, side right | press, focus, current, count |
| [Touch card](components/touch-card.html) | A card that is one large target | link, button, fact; attention | press, focus |
| [Touch count](components/touch-count.html) | A number to read at a glance and tap | default, bad | press, focus |
| [Dictate](components/dictate.html) | Speak instead of typing | — | idle, listening, problem, unsupported |
| [Tabs](components/tabs.html) | Underlined tabs for sections in a panel | underline | hover, focus, selected |
| [Flexible panes and safe linked views](components/flexible-layouts.html) | Resizable multi-container layouts, sandboxed embeds and link options | FlexibleLayoutView, WebPageView, LinkOptionsInspectorView | selected, resizing, blocked-url, embed-error, valid-link |
| [Breadcrumb](components/breadcrumb.html) | Where a page sits in a hierarchy | full, collapsed | hover, focus, current |
| [Pagination](components/pagination.html) | Pages and Show more | numbered, show more | focus, current, disabled |
| [Skip link](components/skip-link.html) | Jump past the header | — | focused |

### Containers and overlays

| Component | What it is | Variants | States |
|---|---|---|---|
| [Card](components/card.html) | A bordered surface that groups content | default, interactive, selected, flush, well | hover, selected |
| [Dialog](components/dialog.html) | Centred modal over the scrim | sm, md, lg; form, confirm, consent | open, busy, invalid, failed |
| [Drawer](components/drawer.html) | Panel from the right: job detail and settings | default, wide | open, busy, failed |
| [Tooltip](components/tooltip.html) | A short label on hover or focus | text | visible |
| [Divider](components/divider.html) | A 1px line between groups | horizontal | — |
| [Layout primitives](components/layout.html) | App shell, factory grid with draggable dividers, panels, stack, cluster | app, factory layout, panel, stack, cluster | — |

### Data display

| Component | What it is | Variants | States |
|---|---|---|---|
| [Table](components/table.html) | Rows of facts with quiet heads and 1px lines | default, numeric | hover, selected |
| [Sort header](components/sort-header.html) | A column head that sorts its table | default, hover, focus, ascending, descending | — |
| [Streaming table](components/streaming-table.html) | Streaming telemetry rows around unchanged Table | live, paused, filtered, column order, datum detail | nominal, warning, critical, stale, missing |
| [Latest values and autoflow](components/latest-values.html) | Single/grouped latest-value tables and flowing columns | LatestTable, LatestTableSet, AutoflowView | nominal, warning, critical, stale, missing |
| [Live plots](components/plots.html) | Single, overlaid and stacked live plots with legends and shared cursor | PlotView, PlotLegend, StackedPlotView | live, paused, zoomed, cursor, gaps, limits, empty |
| [Bar, scatter and series inspector](components/charts.html) | Categorical bars, X/Y scatter plots and series display inspector | BarGraphView, ScatterPlotView, PlotSeriesInspector | valid, missing/invalid, empty, edited, restored |
| [List](components/list.html) | Rows of items with a title and meta | two-line, interactive | hover, focus |
| [Description list](components/description-list.html) | Facts: a subtle term and its value | default, narrow, mono values | — |
| [Avatar](components/avatar.html) | Initials or an icon in a rounded tile | sm, md, lg | — |
| [Badge](components/badge.html) | A small toned label | neutral, info, success, warning, danger, count | — |
| [Chip](components/chip.html) | A small toggleable label | filter | hover, focus, selected |
| [Priority tag](components/priority-tag.html) | High or Low priority; hidden for normal | high, low | — |
| [Status label](components/status-label.html) | A job's status in toned words | blocked, queued, running, succeeded, failed, cancelled, cancelling | — |
| [Run status](components/run-status.html) | A workflow run's status as an icon, a colour and a word | blocked, queued, running, paused, needs review, succeeded, completed with gaps, failed, cancelled | — |
| [Steps](components/steps.html) | Numbered steps for a task done once, with a note | with or without a note | — |
| [Status track](components/status-track.html) | Four segments: Blocked, Queued, Running, Done | blocked, queued, running, succeeded, failed, cancelled; with or without dependencies | running sheen |
| [Status dot](components/status-dot.html) | A computer's state as a 10px dot | running, idle, paused, offline, incompatible | — |
| [Meter](components/meter.html) | CPU as a thin bar and a mono percentage | normal, hot, none | — |
| [Dial and meter gauges](components/gauges.html) | Configurable filled/needle dials, vertical/inverted meters and options inspector | GaugeView, GaugeOptionsInspector | nominal, warning, critical, out-of-range, zero, stale, missing |
| [Conditions, filters and summaries](components/conditions.html) | Condition sets, derived values, telemetry filters and condition-driven widgets | ConditionSetView, DerivedView, FilterInspectorView, SummaryWidgetView, ConditionWidgetView | live, test-data, matched, fallback, missing-input, filtered |
| [Imagery, annotations and orientation](components/imagery.html) | Chronological thumbnail history, zoom/pan stage, aligned annotations and compass | ImageryView, ImageryTimeView, AnnotationsLayer, Compass | zoomed, panned, restricted, annotated, missing-imagery |
| [Timeline and event tracks](components/timeline.html) | Aligned time axis, resizable strip rows, event tracks and independent bounds | TimeAxis, TimeStripRow, TimeStripView, EventTrackView | fixed, realtime, independent-bounds, selected, restricted |
| [Plans, Gantt charts and time lists](components/plans.html) | Grouped plan lanes, Gantt progress bars, sortable time lists and inspectors | PlanView, GanttView, TimeListView, ActivityInspectorView, PlanMonitoringView | past, current, upcoming, read-only, filtered-selection, rejected-update |
| [Fault list and operational indicators](components/faults.html) | Live fault table with acknowledge/shelve around unchanged Table and DescriptionList | FaultList | active, acknowledged, shelved, pending, rejected, no-permission |
| [Run score](components/run-score.html) | Work finished between the owner’s interventions, for a run or a period | default, period, loading, empty, error, estimated | — |
| [Slots](components/slots.html) | One pip per job slot, filled when busy | 1–8 slots | — |
| [Latency](components/latency.html) | Three rising bars and the round trip in ms | 3, 2, 1 bars; local; none | — |
| [Code block and output](components/code-block.html) | Inline code and preformatted output | inline, block, output, with Copy | — |

### Feedback

| Component | What it is | Variants | States |
|---|---|---|---|
| [Toast](components/toast.html) | A short-lived update, bottom right | info, success, warning, danger; with action | stacked, leaving |
| [Banner](components/banner.html) | Factory-wide news under the header | info, success, warning, danger; with action | persistent |
| [Alert](components/alert.html) | A bordered message with a toned edge | info, success, warning, danger | — |
| [Inline message](components/inline-message.html) | A message inside a dialog or panel | info, success, warning, danger | — |
| [Progress bar](components/progress.html) | Determinate and indeterminate progress | determinate, indeterminate, success | — |
| [Spinner](components/spinner.html) | A small busy indicator | sm, lg | — |
| [Skeleton](components/skeleton.html) | Pulsing placeholders in the shape of the content | text, tag, track, ring | pulse |
| [Empty state](components/empty-state.html) | No jobs yet, no jobs match, could not load | start-aligned in a panel, centred | — |
| [Entry list](components/entry-list.html) | Values the owner adds and removes, one per row | with values, empty | — |
| [Error page](components/error-page.html) | When a whole page cannot be shown | service unreachable | — |
| [Offline page](components/offline-page.html) | Shown when Tutti on this computer cannot be reached | one | offline |

### Tutti

| Component | What it is | Variants | States |
|---|---|---|---|
| [Brand lockup](components/brand-lockup.html) | The mark and wordmark, drawn in theme colours | lockup, mark; 24/64px | — |
| [Network ring](components/network-ring.html) | The mark made live: computers around the running count | live, looking for peers, isolated, selected | link pulse, beacon |
| [Computers table](components/computers-table.html) | One row per computer: status, slots, CPU, latency | self, running, idle, paused, offline, incompatible | hover, selected, loading |
| [Job list](components/job-list.html) | One row per job: title, computer, track, time | blocked, queued, running, succeeded, failed, cancelled | hover, focus, dimmed, loading |
| [Job filters](components/toolbar.html) | Search and computer filter above the job list | search, computer select | filtered |
| [Activity feed](components/activity-feed.html) | Newest factory events with a clock time | claim, pass, fail, leave, info, queue | loading |
| [Output log](components/output-log.html) | Live agent output with clock times | live, finished, failed | streaming, scrolled up |
| [Settings parts](components/settings-parts.html) | Setting row, toggle tags, agent check, join code | setting row, toggle tags, agent check, join code | on/off, masked/revealed |
| [Install app](components/install-app.html) | Install Tutti under About in Settings | one | offered, busy |
| [Settings layout](components/settings-layout.html) | The Settings page frame: back link, sections, heading | side nav, tabs | current section |
| [Settings section](components/settings-section.html) | A part of a section: heading and hint beside the content | last | loading |
| [Address field](components/address-field.html) | The address a client uses, in mono, with Copy | empty | copied |
| [Access list](components/access-list.html) | Who may reach Tutti: a switch or a fixed answer | switch row, fixed row | off, on, busy, saved |
| [Page layout](components/page-layout.html) | A page of its own under the factory: the Jobs link back and one column | — | back link hover |
| [Pairing code](components/pairing-code.html) | A code that works once, to type on another device | — | counting down, no address |
| [Schema check](components/schema-check.html) | Whether a job's JSON output matched the schema it asked for | — | no schema, not checked yet, matched, didn't match, not checked |
| [Callback status](components/callback-status.html) | Where a job sends its signed callback, and whether the client heard | — | no callback, not sent yet, sent, failed, failed without sending |
| [Copy button](components/copy-button.html) | Copies a text and says so for a moment | default, compact | copied |
| [Token status](components/token-status.html) | A client token's status | active, never used, revoked | — |
| [Consent list](components/consent-list.html) | What accepting jobs means, item by item | three items | — |
| [Welcome parts](components/welcome-parts.html) | Choice cards and Factories on this network | choice cards, nearby list, empty | — |

## Patterns

| Pattern | Covers |
|---|---|
| [Forms](patterns/forms.html) | Fields in dialogs and drawers, validation, busy and failed, [chaining Runs after](patterns/forms.html#chaining), [workflow pauses](patterns/forms.html#workflow-pauses), [workflow run wizard](patterns/forms.html#workflow-wizard) |
| [Feedback and loading](patterns/feedback-and-loading.html) | Which feedback for which event; skeletons in the shape of content |
| [Empty and error states](patterns/empty-and-error-states.html) | Left-aligned states inside panels; alone and isolated |
| [Navigation and page structure](patterns/navigation.html) | One factory page, the welcome page, overlays on top |
| [Dialogs and overlays](patterns/dialogs-and-overlays.html) | Dialog vs drawer; scrim, focus, Escape |
| [Data tables and lists](patterns/data-tables-and-lists.html) | Computers table, job list, activity feed, [artifact downloads](patterns/data-tables-and-lists.html#artifacts), [workflow files](patterns/data-tables-and-lists.html#workflow-files), [workspace search](patterns/data-tables-and-lists.html#workspace-search) |
| [Notifications](patterns/notifications.html) | Toasts, banners and [workflow email](patterns/notifications.html#email) |
| [Content and tone](patterns/content-and-tone.html) | Voice, verbs, numbers, the error formula |

## Tokens

- [`tokens/tokens.css`](tokens/tokens.css) — the source of truth: primitives, semantic tokens (`--color-*`, `--text-*`, `--radius-*`, `--shadow-*`, `--duration-*`, `--z-*`, `--layout-*`, `--control-height-*`), dark on `:root`, light via `[data-theme="light"]` or the OS, and reduced-motion, more-contrast and forced-colours overrides.
- [`tokens/tokens.json`](tokens/tokens.json) — DTCG export generated by `tokens_to_json.py`. Do not edit by hand.
- [`tokens/contrast-pairs.json`](tokens/contrast-pairs.json) — every foreground/background pair the components rely on, checked in both themes.
- [`assets/components.css`](assets/components.css) — the product stylesheet: BEM, token-driven, no raw colours.
- [`assets/ds.css`](assets/ds.css), [`assets/ds.js`](assets/ds.js) — documentation chrome only.

## Deviations from Magic Patterns

| Where | Magic Patterns | Here | Why |
|---|---|---|---|
| Light ok text | `#1F7F55` | `#1E7C53` | 4.49:1 on Paper; now 4.6:1 |
| Light warn text | `#9A6512` | `#976311` | 4.47:1 on Paper; now 4.6:1 |
| Dark subtle text | `#827C73` | `#8A847A` | 4.5:1 on the raised ground |
| Breakpoints | 640 / 768 / 1024 / 1280 | 576 / 768 / 992 / 1200 for layout; 640 for padding | L2-055 |
| CPU column | hidden under 640 px | hidden under 768 px | L2-055 AC5 |
| Running job titles | rows only select | links to the job drawer | L2-039 AC2 |
| High priority ground | Signal at 15% | `--color-accent-subtle` | keeps 11px text at 4.5:1 |
| Workflow email | Responsive HTML design | Embedded images and system fonts | Email works without a connection to a font or image host. The optional dark theme depends on the inbox. |
| Workflow wizard | Standard 36 px actions | 44 px phone actions | Comfortable tapping on the full-height dialog. |

## Verification

The workflow wizard update passed the structure check across 126 pages, all 158 contrast checks and the mock checker across 326 states. The token export is unchanged. The dialog anatomy example now fills its frame.

The 2026-12-23 email update passed the structure check across 126 pages, all 158 contrast checks and the mock checker across 294 states. The four new typography and layout tokens bring the export to 266 tokens.

Run on 2026-12-19:

| Check | Result |
|---|---|
| `check_design_system.py docs/design-system` | 84 pages (12 foundations, 63 components, 8 patterns, index) |
| `check_contrast.py tokens/tokens.css --theme dark` / `--theme light` | 78 passed, 0 failed, 0 unresolved in each theme |
| `tokens_to_json.py tokens/tokens.css` | 262 tokens written to `tokens.json` |

## Changelog

- 2026-12-19: first extraction from the mocks.
- 2026-12-19: merged with `main`; the Issues Viewer uses this system. Requirement IDs renumbered (L1 +1, L2 +3).
- 2026-12-19: reworked to implement the Magic Patterns design "Tutti App": dark-first theme, Inter + JetBrains Mono, 1px panel lines, the factory page (network ring, computers table, job list with status tracks, activity feed), new drawers and dialogs. New pages: network ring, computers table, status track, status dot, meter, slots (replaces slot meter), latency, priority tag, status label, sync pill, status tabs, segmented control, activity feed, banner, job list, output log, settings parts, consent list, theme toggle, welcome parts. Retired: job board, job card, peer card, node pill, slot meter. Light ok and warn text darkened slightly for contrast.
- 2026-12-21 · Added the workflow card, connection ports, canvas, inspector and Workflows shortcut using existing tokens.
- 2026-12-21 · Added the workflow template row, inline delete confirmation and save actions to cards and forms.
- 2026-12-21 · Documented loop cards, interval feedback, repeat scope and the active schedule.
- 2026-12-21 · Added task generation controls and review and result rows for workflow jobs.
- 2026-12-21 · Added shared and job parameter fields, insert controls and a run dialog with a prompt preview. All use existing tokens.
- 2026-12-21 · Added grouped artifact downloads to Data tables and lists for Job Detail and Workflows. Existing type, space, button, border and feedback tokens cover all states. Underline producer links to distinguish them without colour.
- 2026-12-21 · [Description lists](components/description-list.html#variants) and job prompts wrap long values inside their columns, including file paths and JSON.
- 2026-12-21 · Added upload and download icons and extended the workflow list pattern to cover file selection, template actions and draft review.
- 2026-12-22 · Added workspace search, match highlighting and active options using existing tokens.
- 2026-12-23 · Added the workflow pause inspector and owner action to Forms. The pattern uses existing warning, type, spacing and surface tokens.
- 2026-12-23 · Added the [workflow email pattern](patterns/notifications.html#email) and its two shared images. The 600 px measure uses <code>--layout-email-width</code>. Short headlines use <code>--line-height-display</code> and <code>--letter-spacing-display</code>. The status uses <code>--letter-spacing-status</code>. The pattern reuses the existing Night, Paper, Signal, text and button colors.

- 2026-12-23 · Added the [workflow run wizard](patterns/forms.html#workflow-wizard) and the sparkles icon. The pattern combines the existing dialog, progress, button and field styles with a wrapping help bubble. It reuses the current tokens.
- 2026-12-24 · Added the `Failed` tab to [Status tabs](components/status-tabs.html) and the `.job-filters__computer` select to [Job filters](components/toolbar.html) using existing tokens.
- 2026-12-24 · Added the full screen toggle, the Install app row and the offline page for the installable app (289), using existing tokens. All three are designed and not yet built.
- 2026-12-27 · [340](../issues/340-tablet-full-screen.md) gives the full screen toggle a touch variant in tablet navigation, dialogs and Across the room. The existing tablet sizes and surface colours apply.
- 2026-12-27 · [341](../issues/341-tablet-desktop-mode.md) adds a labelled Desktop button beside Full screen on the host computer, including Across the room. The two actions share a row above the places on narrow screens.
- 2026-12-27 · [342](../issues/342-tablet-notifications.md) keeps tablet controls reachable above or below a scrollable [notification stack](components/toast.html).
- 2026-12-27 · [343](../issues/343-tablet-terminal.md) adds a labelled Terminal button and the `square-terminal` icon to the host's tablet controls. The three controls take two rows in the side bar and a row of their own at the bottom.
- 2026-12-29 · [403](../issues/403-chain-jobs-and-workflows.md) extends [Job picker](components/job-picker.html) with mixed Job/Workflow chips and options (`.job-picker__kind`, `.job-picker__chip-icon`, `.job-picker__option-icon`, `.job-picker--invalid`), adds the `Blocked` state (`.run-status--blocked`) to [Run status](components/run-status.html), and adds the [chaining pattern](patterns/forms.html#chaining) to Forms using existing tokens. No token changes.
