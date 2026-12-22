# 212 — Bring Cupola’s missing Angular components into Tutti’s library and design system

**Status:** Completed · **Type:** Epic · **Journey:** n/a · **Effort:** 59 days

## Goal

Give Tutti developers every distinct Cupola dashboard capability through the existing `@tutti/components` package and a matching example in the Tutti design system. Preserve existing Tutti controls exactly as they are, even where Cupola offers additional behaviour.

## Requirements

- To be added (L2-NNN) — define the missing library behaviour during implementation.
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- Detailed design for the additions is to be written during implementation.

## Scope and source

The baseline is [Cupola at 4c71a13](https://github.com/QuinntyneBrown/Cupola/tree/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects) and [Tutti at eb445e5](https://github.com/QuinntyneBrown/tutti/tree/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components). Review all 18 [shared components](https://github.com/QuinntyneBrown/Cupola/tree/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/components/src/lib), 76 [application components](https://github.com/QuinntyneBrown/Cupola/tree/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app) and the [root wrapper](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/app.ts). The test bootstrap fixture is excluded. The child issues link each of the 95 declarations once, including matches that must stay unchanged. Of these, 33 are marked for reuse or composition only and 62 are candidates for distinct behaviour. Several declarations can map to a single Tutti export.

Also check the [nine component chapters](https://github.com/QuinntyneBrown/Cupola/tree/4c71a132ce06a577c0d79ca5c5c055379eac6235/docs/mocks/design-system/components) and [eight dashboard patterns](https://github.com/QuinntyneBrown/Cupola/tree/4c71a132ce06a577c0d79ca5c5c055379eac6235/docs/mocks/design-system/patterns). Some controls appear only in the design, including [button examples](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/docs/mocks/design-system/components/buttons.html). Distinguish those examples from exported Angular classes.

## Rules for every slice

1. Compare the user action, result and states against current Tutti controls before writing code. If the same control exists, skip it. Record both implementations and the difference below, including anything Cupola does better. Extra options, visual variants, events or disabled states do **not** justify a port. Leave the existing implementation, API, styles, tokens, defaults, tests and examples intact. No parallel component, subclass, wrapper or feature patch to close the gap.
2. For a genuinely different task, compose unchanged primitives. A telemetry view can manage a live series, filters and pause around Table. It cannot add features to Table or introduce a replacement table. If another slice has already supplied an equivalent, update the comparison and skip it.
3. Put new components in `frontend/projects/components/src/lib`, export them through `src/public-api.ts` and demonstrate consumption via `@tutti/components`. Use typed data, events and host callbacks. Keep Cupola services, domain storage, shell bootstrap and backend dependencies out of the package. Use separate TypeScript, HTML and SCSS files, Tutti selectors and BEM.
4. Follow **Tutti Peer Network Branding**, with Inter, JetBrains Mono, Signal accents and existing light and dark themes. Extend `docs/design-system/` only for missing capabilities. Add descriptive component pages, usage, public inputs and outputs, states, examples and index links. Document compositions under patterns and link existing controls once. Add semantic tokens only where needed, preserve old values and run `npm run sync:tokens` from `frontend/`.
5. Close the epic only when every source declaration and catalog example has a documented outcome. For each addition link the public export, catalog example and passing acceptance test. For each skipped match keep the comparison below. Check keyboard and pointer interaction, focus, reduced motion, contrast and responsive behaviour in both themes. Verify the library build, existing callers and root `npm test`. Test Angular behaviour in the consuming application or library, keeping the static design system free of unit tests.

## Existing Tutti equivalents

**All rows below are skipped.** Each row covers a control or family. The comparison includes design-only examples and parts of larger views, so row counts differ from the Angular inventory. The shared task is the reason to keep Tutti. Differences are recorded for reference only. A more capable Cupola example remains out of scope when the same task already exists.

| Cupola example | Keep unchanged in Tutti | Shared task | Cupola behaviour | Tutti behaviour and difference |
| --- | --- | --- | --- | --- |
| Buttons (design system) | [Button](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/button/button.ts) | Invoke an action or show it as unavailable | Filled, tonal, outlined, text and danger. Specifies 32px height, 3px radius, a reason tooltip when unavailable and hiding inapplicable actions. | Primary, secondary, ghost, danger, danger-quiet, link and pill. Three sizes, block and collapse. Busy shows a spinner and disables native buttons. Disabled anchors use aria-disabled. Both designs have disabled and busy states. |
| Icon buttons | [IconButton](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/icon-button/icon-button.ts) | Run a labelled icon action | 28px small example, active/pressed state and tooltip guidance. | 32/36px. Required label supplies accessible name and title. No dedicated pressed input. |
| Toggle groups, folder-view-toggle | [ButtonGroup](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/button-group/button-group.ts), [SegmentedControl](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/segmented-control/segmented-control.ts) | Choose one view or mode | Icon grid/list choices write a URL parameter. | Modelled choice with caller-owned routing. SegmentedControl uses radio semantics. |
| form | [Form](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/form/form.ts), [FormActions](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/form-actions/form-actions.ts) | Group fields and submit | Builds rows from a schema and emits saved values or cancellation. | Projects fields and actions. Suppresses browser validation and focuses the first invalid field. |
| Field anatomy, composite | [FormField](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/form-field/form-field.ts), [FormRow](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/form-row/form-row.ts) | Label and group related inputs | Fieldset with a legend and text input in code. The design shows grouped criteria. | Label association, help, warning and error messages, responsive row layouts. |
| text-field, simple locator | [TextField](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/text-field/text-field.ts), [Icon](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/icon/icon.ts) | Enter text or a location string | Control key and placeholder. Locator adds a folder glyph. | Supports named types, mono, search, sizes, validation and touch. The tree picker in the design is a separate interaction. |
| text-area | [Textarea](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/textarea/textarea.ts) | Edit several lines | Three rows and placeholder with valueChange. | Configurable rows, length limit, optional counter, mono and validation. |
| select-field | [Select](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/select/select.ts) | Choose a single option | Returns the original option value by index, including non-string values. | String values with labels, disabled options and field feedback. No value-type expansion. |
| checkbox | [Checkbox](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/checkbox/checkbox.ts) | Toggle a boolean | Coerces the supplied value to checked and emits changes. | Also supports indeterminate, description, required, disabled and invalid states. |
| toggle-switch | [Switch](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/switch/switch.ts) | Switch a boolean on or off | Emits an inverted value on click. | Requires a label. Supports manual confirmation, label position and disabled state. |
| Radio choices | [RadioGroup](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/radio-group/radio-group.ts) | Choose one criterion mode | Examples use any, all and custom conditions. | Named native radio group and legend with optional descriptions. |
| menu | [Menu](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/menu/menu.ts) | Choose an available command | Renders supplied items and emits the item. Contextual placement is handled separately. | Own trigger, selection by ID, shortcuts, dividers, disabled and danger items. |
| super-menu | [Menu](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/menu/menu.ts) | Choose a create action | A focus or pointer change previews the item’s name, glyph and description in a second pane. | Single action list. Leave the preview pane out. |
| tooltip | [Tooltip](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/tooltip/tooltip.ts) | Explain a focused or hovered control | Optional second data line and a separate service and directive. | Wraps the trigger, supports a shortcut and Escape dismissal. Keep the existing API. |
| app root, app-bar, app-logo | [AppFrame](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/app-frame/app-frame.ts), [TopBar](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/top-bar/top-bar.ts), [Lockup](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/lockup/lockup.ts), [Mark](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/mark/mark.ts) | Frame and identify the workspace | Root hosts the shell. Logo opens About. Header contains global search and Create. | Skip target, factory identity, network, settings, theme and new-job actions. Keep Tutti branding and header. |
| toolbar-container | [Toolbar](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/toolbar/toolbar.ts), [IconButton](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/icon-button/icon-button.ts) | Group contextual commands | Renders configured controls with pressed state and glyphs. | Projects host controls under an optional label. |
| tabs-view and inspector tabs | [Tabs](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/tabs/tabs.ts), [StatusTabs](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/status-tabs/status-tabs.ts) | Select a panel | Object tabs carry glyphs and can retain or destroy inactive views. Keep these loading options out of Tutti. | ID, label, controlled panel and roving keyboard focus. Domain content stays with the host. |
| Dialogs, preview, about-dialog, licenses | [Dialog](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/dialog/dialog.ts), [Drawer](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/drawer/drawer.ts) | Present modal or secondary content | Specific content, large preview, licence overlay and progress layouts. | Heading, size, busy and focus handling with caller content. No new dialog variants. |
| notification-area, banners and snackbars | [Banner](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/banner/banner.ts), [Toast](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/toast/toast.ts), [ToastRegion](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/toast-region/toast-region.ts), [Progress](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/progress/progress.ts) | Communicate activity and outcomes | Severity banners can include progress and dismissal. | Banner persists with its condition. Toast handles dismissal in a live region. Progress is separate. |
| Chips, tags and badges | [Chip](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/chip/chip.ts), [TagInput](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/tag-input/tag-input.ts), [Badge](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/badge/badge.ts) | Show a choice, tag or count | Examples include severity counts and annotation tags. | Pressed toggle, editable tags and toned counts are separate controls. |
| Status and progress indicators | [StatusDot](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/status-dot/status-dot.ts), [StatusLabel](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/status-label/status-label.ts), [SyncPill](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/sync-pill/sync-pill.ts), [Progress](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/progress/progress.ts), [Spinner](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/spinner/spinner.ts) | Show state and progress | Socket, persistence, role and performance examples use a priority bar. | Factory sync, labelled state and determinate or indefinite progress. Ordering belongs to the new strip. |
| User and role display | [Avatar](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/avatar/avatar.ts), [Select](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/select/select.ts) | Identify a user and choose a role | Identity and active role share an indicator popup. | Initials, icon or image and a separate selector. No account logic. |
| Cards, panes, dividers, empty states | [Card](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/card/card.ts), [Panel](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/panel/panel.ts), [Divider](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/divider/divider.ts), [EmptyState](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/empty-state/empty-state.ts) | Frame or separate content and show absence | Object headers, collapsible panes and folder cards. | Heading, selection, rules, optional icon and error layouts. Resizing belongs to the new splitter. |
| folder-view, folder-list-view, elements-inspector-view | [Card](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/card/card.ts), [List](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/list/list.ts), [ListItem](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/list-item/list-item.ts) | Show collections as cards or rows | Object paths, glyphs and selection contexts. | Projected content and interactive rows. Keep object bindings outside the primitives. |
| generic-view, properties-inspector-view, datum-detail-view, fault-inspector | [DescriptionList](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/description-list/description-list.ts), [Fact](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/fact/fact.ts) | Show labelled facts | Object metadata, a numeric datum table or fault-specific fields. | Native description pairs with optional narrow layout. Supply domain fields as content. |
| Table, pagination | [Table](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/table/table.ts), [Pagination](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/pagination/pagination.ts) | Display rows and move between pages | Telemetry cells, limits, row marking, paging and export examples. | Captioned projected table with flush/fixed modes and compact phone pagination. Streaming is a separate view. |
| Horizontal percentage meter | [Meter](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/meter/meter.ts) | Read a filled percentage bar | Configurable source, bounds and thresholds. | 0–100, hot above 85, null shown as a dash. Keep these semantics. |
| hyperlink-view | [Link](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/link/link.ts), [Button](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/button/button.ts) | Follow a link | Saved display mode and browsing target. | Native anchor or button styling and optional arrow. Target policy stays with the host. |
| operator-status-indicator, poll-question | [Select](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/select/select.ts), [TextField](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/text-field/text-field.ts), [Button](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/button/button.ts) | Pick a status or set a question | Provider-backed choices and a draft question with Set. | Host supplies choices and submit handlers. No poll-specific field or selector. |
| Column selection menu | [Menu](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/menu/menu.ts), [Checkbox](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/checkbox/checkbox.ts) | Choose visible columns | Visibility and ordering share a column-specific menu. | Generic commands and independent checks. Host the reorder action in the streaming view without changing Menu. |
| Loading and error feedback | [Skeleton](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/skeleton/skeleton.ts), [InlineMessage](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/inline-message/inline-message.ts), [Alert](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/alert/alert.ts) | Explain a pending or failed request | Table loading, import rejection and failed-save messages use context-specific copy. | Placeholder surfaces and feedback tones with existing alert or status semantics. |
| Inspector pane | [Panel](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/panel/panel.ts), [Tabs](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/tabs/tabs.ts), [Drawer](https://github.com/QuinntyneBrown/tutti/blob/eb445e57564a343aee0569056b1e19af1cd3d239/frontend/projects/components/src/lib/drawer/drawer.ts) | Inspect the selection in a secondary surface | Registered inspector views in a resizable side pane. | Section, tab navigation and modal drawer. Compose the surface using the workspace splitter. |

## Distinct tasks built with existing controls

| New task | Nearest Tutti control | Why the task is distinct |
| --- | --- | --- |
| Numeric field, combined date and time, file chooser | TextField | TextField supports separate date and time strings. Numeric conversion, a combined timestamp and local file selection need their own input semantics. |
| Suggestions and destination tree | JobPicker, TextField, SidebarNavigation | JobPicker selects multiple job IDs. A free-text suggestion field accepts arbitrary input. Choosing an eligible parent in a hierarchy requires tree selection. |
| Split workspace and dashboard layouts | AppFrame, Layout, Panel | Users move and resize content and save layout geometry. Static grids and panels remain unchanged. |
| Live plots, dials and tables | Meter, Table, Progress | Time windows, coordinated cursors, streams and dial geometry are separate tasks. Reuse the existing bar for horizontal percentages. |
| [Object and annotation search](219-cupola-search.md) | TextField in search mode, List | The job board filters local jobs. Cupola’s grand search distinguishes objects from notes, shows a glyph and opens a route after selection. Tutti groups a host’s results, labels each kind and target in text, and emits the selected identity. The host chooses how to open it. The existing field, list and board remain unchanged. See the [public exports](../../frontend/projects/components/src/public-api.ts), [catalog](../design-system/components/workspace-search.html) and [acceptance fixture](../../frontend/projects/components/src/lib/workspace-search/workspace-search.spec.ts). |
| [Workspace and status strip](217-cupola-shell.md) | AppFrame, TopBar, Lockup, Toolbar, Panel, Tabs, Dialog, Splitter and existing indicators | Cupola app-shell owns tree and inspector widths and subtracts drag deltas on the right. SplitWorkspace projects host panes and uses two keyboard-accessible separators. Compose inspector-pane with Panel and Tabs. Cupola status-bar reads registered indicators from a service. StatusStrip orders host labels by priority without registration or domain dependencies. [Exports](../../frontend/projects/components/src/lib/public-navigation.ts) · [Catalog](../design-system/components/workspace.html) · [Tests](../../frontend/projects/components/src/lib/split-workspace/split-workspace.spec.ts) |
| [Tree and splitter](216-cupola-tree.md) | SidebarNavigation, ListItem, Divider, Panel | Static links, rows, rules and panels stay unchanged. Cupola tree and tree-node use the last key for selection. ObjectTree resolves paths through the host and matches every ID. Selectable emits additive intent in place of a selection service. Splitter adds bounded keyboard and pointer sizing to Cupola’s drag delta. Compose tree-pane with these controls and host actions, leaving routing and menus with the caller. [Exports](../../frontend/projects/components/src/lib/public-navigation.ts) · [Catalog](../design-system/components/object-tree.html) · [Tests](../../frontend/projects/components/src/lib/object-tree/object-tree.spec.ts) |
| [Dashboard canvas](228-cupola-canvas.md) | Button, ObjectView, BrowseObject | Cupola display-layout-view also rotates, copies and selects multiple items. Its layout-frame merges live styles and embedded-object-view resolves providers. Tutti keeps Button actions and 218’s typed preview contract unchanged. SplitWorkspace resizes panes and ObjectBrowser previews one object. Neither arranges simultaneous live views. DashboardCanvas adds single selection, bounded grid moves and resizing, a token accent and host commits without services. [Export](../../frontend/projects/components/src/public-api.ts) · [Catalog](../design-system/components/dashboard-canvas.html) · [Tests](../../frontend/projects/components/src/lib/dashboard-canvas/dashboard-canvas.spec.ts) |
| [Folder browsing](218-cupola-browse.md) | ObjectTree, Card, ListItem, ButtonGroup, Dialog, DescriptionList | Cupola browse selects the current object through a service. Its view-host reads a URL key and ranks providers. Tutti loads a path, emits folder navigation and leaf selection, and disposes a typed preview chosen by exact type. The caller owns presentation and routing. Keep the five folder, toggle, preview and generic matches above unchanged. [Exports](../../frontend/projects/components/src/lib/public-navigation.ts) · [Catalog](../design-system/components/object-browser.html) · [Tests](../../frontend/projects/components/src/lib/object-browser/object-browser.spec.ts) |
| Timeline and notebook | ActivityFeed, OutputLog | Users coordinate events on an axis or edit sections, pages and snapshots. Existing feeds and logs retain their current read behaviour. |

### Numeric entry (213)

Cupola’s number-field converts raw input to a number or null through an untyped output. Tutti’s [NumberField](../../frontend/projects/components/src/lib/number-field/number-field.ts) exports a nullable number model and flags incomplete edits separately. TextField returns strings. Keep the form, field, text, textarea, select, checkbox and switch comparisons above unchanged. The native number input uses FormField for feedback and Form for focus, without a schema renderer.

[L2-213 — Numeric form entry](../specs/L2.md#l2-213-numeric-form-entry) · [Public forms](../../frontend/projects/components/src/lib/public-forms.ts) · [Catalog and API](../design-system/components/number-field.html) · [Acceptance test](../../frontend/projects/tutti/src/app/number-field.spec.ts)

### Local field choices (214)

Cupola autocomplete emits editable text. JobPicker chooses multiple jobs, so SuggestionField uses a native list with free entry. LocalDateTime keeps one local string where TextField handles separate dates and times. FileField matches Cupola’s filename or null without reading bytes. The design-only destination choice uses ObjectTree with path validation and inline reasons. Unavailable rows remain navigable to reach children. Keep the simple locator as TextField and composite as FormRow.

[L2-214](../specs/L2.md#l2-214-local-field-choices) · [Public exports](../../frontend/projects/components/src/lib/public-forms.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/local-fields.spec.ts) · [SuggestionField](../design-system/components/suggestion-field.html) · [LocalDateTime](../design-system/components/local-date-time.html) · [FileField](../design-system/components/file-field.html) · [DestinationPicker](../design-system/components/destination-picker.html)

### Range sliders and palette swatches (215)

`RangeSlider` provides bounded keyboard/pointer stepping, min/max bounds, mono value+unit readout and Reset back to `defaultValue`. `SwatchPicker` provides a constrained WAI-ARIA `radiogroup` palette (`TUTTI_PALETTE_SWATCHES` or custom `PaletteSwatch[]`) exposing selected swatch names in text, roving tabindex and visible focus without relying on colour alone. Cupola's menu, super-menu and tooltip remain skipped in favour of existing Tutti `Menu`, `IconButton`, `Tooltip`, `RadioGroup` and `SegmentedControl`.

[L2-215](../specs/L2.md#l2-215-range-sliders-and-palette-swatches) · [Public forms](../../frontend/projects/components/src/lib/public-forms.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/visual-controls.spec.ts) · [RangeSlider](../design-system/components/range-slider.html) · [SwatchPicker](../design-system/components/swatch-picker.html)

### Streaming telemetry table (222)

`StreamingTable` composes unchanged `Table`, `Menu`, `Checkbox` and `DescriptionList` for historical and live rows with pause buffering, filtering, sorting, row marking, column visibility/ordering and datum details. Cupola's `column-menu` and `datum-detail-view` remain skipped in favour of existing Tutti primitives.

[L2-222](../specs/L2.md#l2-222-streaming-telemetry-table) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/streaming-table.spec.ts) · [StreamingTable](../design-system/components/streaming-table.html)

### Latest value tables and autoflow (223)

`LatestTable`, `LatestTableSet` and `AutoflowView` select the highest-timestamp sample per source inside active time bounds using `reduceLatestEntries` around unchanged `Table` and `Badge`, cleanly dropping removed sources and never regressing to older samples.

[L2-223](../specs/L2.md#l2-223-latest-value-tables-and-autoflow-view) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/latest-values.spec.ts) · [Latest values](../design-system/components/latest-values.html)

### Live plots and shared cursor (224)

`PlotView`, `PlotLegend` and `StackedPlotView` render single, overlaid and stacked SVG time-series plots with grids, axes, warning/danger limit lines, null-gap segmentation, interactive pointer/keyboard pan, zoom, pause and reset, and synchronized cursor and time bounds across stacked panes.

[L2-224](../specs/L2.md#l2-224-live-plots-with-legends-and-shared-cursor) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/plots.spec.ts) · [Live plots](../design-system/components/plots.html)

### Bar, scatter and series displays (225)

`BarGraphView`, `ScatterPlotView` and `PlotSeriesInspector` render labelled categorical bars and paired X/Y scatter plots with explicit missing/invalid sample reporting and let users configure series colours (via `SwatchPicker`), markers, lines, interpolation, axis assignment and display toggles with one-click baseline restoration.

[L2-225](../specs/L2.md#l2-225-bar-scatter-and-plot-series-configuration) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/charts.spec.ts) · [Bar, scatter &amp; series](../design-system/components/charts.html)

### Configurable dial and meter gauges (226)

`GaugeView` provides filled and needle SVG dials plus vertical and inverted meters while delegating `meter-horizontal` to unchanged `Meter` (omitting Cupola's horizontal threshold overlays on `Meter` per epic rules). `GaugeOptionsInspector` edits form, bound mode, min/max and warning/danger thresholds while reporting zero, out-of-range, invalid (`—` / "No reading") and stale ("Stale") states in text as well as colour.

[L2-226](../specs/L2.md#l2-226-configurable-dial-and-meter-gauges) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/gauges.spec.ts) · [Gauges](../design-system/components/gauges.html)

### Conditions, filters and summary widgets (227)

`ConditionSetView`, `DerivedView`, `FilterInspectorView`, `SummaryWidgetView` and `ConditionWidgetView` share deterministic evaluators (`evaluateConditionSet`, `evaluateDerived`, `evaluateFilterRules`) for editing criteria, triggers (`any`/`all`/`not`), outputs, derived calculations, filter scopes and non-destructive test-data mode without mutating live readings or modifying existing Tutti form primitives.

[L2-227](../specs/L2.md#l2-227-conditions-filters-and-summary-widgets) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/conditions.spec.ts) · [Conditions &amp; filters](../design-system/components/conditions.html)

### Flexible panes, tabs and safe linked views (229)

`FlexibleLayoutView`, `WebPageView`, `LinkOptionsInspectorView` and `validateSafeUrl` provide selectable frames, keyboard-resizable container splitters, container removal, saved frame accents, strictly sandboxed `http:`/`https:` embeds with URL policy rejection and error recovery, and link formatting around unchanged Tutti `Tabs`, `Link` and `Button`. Cupola `tabs-view` and `hyperlink-view` remain skipped.

[L2-229](../specs/L2.md#l2-229-flexible-panes-hosted-tabs-and-safe-linked-views) · [Public navigation](../../frontend/projects/components/src/lib/public-navigation.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/flexible-layouts.spec.ts) · [Flexible panes &amp; links](../design-system/components/flexible-layouts.html)

### Image history with annotations and orientation (230)

`ImageryView`, `ImageryTimeView`, `AnnotationsLayer`, `Compass` and `sortImageryFrames` provide chronologically sorted thumbnail history (tolerant of out-of-order arrivals), zoom/pan/reset with viewport indicators, brightness and contrast adjustments via unchanged `RangeSlider`, percentage-anchored region annotations that stay aligned across transforms, heading/sun orientation, restricted mode and missing-imagery fallback.

[L2-230](../specs/L2.md#l2-230-image-history-with-annotations-and-orientation) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/imagery.spec.ts) · [Imagery &amp; compass](../design-system/components/imagery.html)

### Coordinated timeline and event tracks (231)

`TimeAxis`, `TimeStripRow`, `TimeStripView`, `EventTrackView` and pure coordinate helpers (`computeAxisTicks`, `percentForTime`) align tick marks and point/duration event markers across resizable rows with fixed/real-time mode toggles, independent bounds that leave global bounds untouched, and restricted interaction enforcement.

[L2-231](../specs/L2.md#l2-231-coordinated-timeline-and-event-tracks) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/timeline.spec.ts) · [Timeline &amp; tracks](../design-system/components/timeline.html)

### Plans, Gantt charts and time lists (232)

`PlanView`, `GanttView`, `TimeListView`, `ActivityInspectorView`, `PlanMonitoringView` and pure temporal helpers (`computeTemporalState`, `computePlanSummary`, `formatDuration`) render grouped plan lanes, Gantt progress bars, sortable/filterable time lists and connected inspectors with boundary-accurate temporal classification, read-only mode, filtered-out selection notices and host-mediated rejected-update reporting.

[L2-232](../specs/L2.md#l2-232-plans-gantt-charts-time-lists-and-activity-inspectors) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/plans.spec.ts) · [Plans &amp; Gantt](../design-system/components/plans.html)

### Live fault list and operational indicators (234)

`FaultList` composes unchanged Tutti `Table` and `DescriptionList`/`Fact` for live fault rows and selected fault details with permission checks, duplicate-submission guards while pending, and accepted/rejected acknowledge and shelve feedback. Operational indicators compose unchanged `StatusStrip`, `Select`, `TextField`, `Button` and `Banner`, keeping Cupola's `fault-inspector`, `notification-area`, `operator-status-indicator` and `poll-question` skipped.

[L2-234](../specs/L2.md#l2-234-live-fault-list-and-operational-indicators) · [Public data](../../frontend/projects/components/src/lib/public-data.ts) · [Acceptance fixture](../../frontend/projects/tutti/src/app/faults.spec.ts) · [Fault list &amp; operations](../design-system/components/faults.html)

### Selection inspector (221)

Cupola’s data-visualization view routes by image hint. SelectionInspector uses a typed image or numeric snapshot and keeps the numeric view’s 30-point trend and two-decimal default. The host provides updates and image descriptions. Elements and properties stay with List, ListItem, DescriptionList and Fact as above. ObjectBrowser previews a child without editing it.

Cupola’s annotations view searches registered tags. Reuse TagInput for free entry and removal without adding a suggestion service. The inspector targets notes by ID and keeps drafts on rejection. The styles view loads a condition set and persists palette changes directly. Tutti uses Select, Switch and Button to request a binding, enablement or a semantic background, border or text tone per condition. The host owns confirmation and storage.

[L2-221](../specs/L2.md#l2-221-selection-inspector) · [Public exports](../../frontend/projects/components/src/lib/public-data.ts) · [Catalog](../design-system/components/inspector.html) · [Acceptance fixture](../../frontend/projects/components/src/lib/selection-inspector/selection-inspector.spec.ts)

### Dashboard time (220)

Cupola conductor reflects a global context. [TimeConductor](../design-system/components/time-conductor.html) uses host ticks and edits UTC bounds with SegmentedControl, FormField and TextField. LocalDateTime edits a single local value. Cupola clock-view reads a registry. [ClockView](../design-system/components/clock-view.html) keeps the UTC/local, hour and seconds choices with a host clock. Cupola timer-view counts down to an absolute timestamp even while paused. [TimerView](../design-system/components/timer-view.html) uses a duration so Pause freezes either direction and Restart resets both. Reuse Button for each action. All matching controls stay unchanged.

[L2-220](../specs/L2.md#l2-220-dashboard-time) · [Exports](../../frontend/projects/components/src/public-api.ts) · [Acceptance fixture](../../frontend/projects/components/src/lib/time-conductor/dashboard-time.spec.ts) · [Pattern](../design-system/patterns/dashboard-time.html)

### Notebook (233)

Cupola notebook-view edits ordered sections, pages and entries, unlike the read-only ActivityFeed and OutputLog. Reuse Button, TextField and Textarea unchanged for commands, names, search and notes. Cupola supports sanitized rich text and local destination storage. Tutti keeps literal text and delegates versioned storage and default destination persistence to the host.

Cupola notebook-embed resolves a live object path for its preview. ObjectBrowser already handles current object previews and ClockView handles running time. Keep both unchanged. A native disclosure in [NotebookView](../../frontend/projects/components/src/lib/notebook-view/notebook-view.ts) shows the copied reading at capture time and emits it for host inspection. No new preview, dialog or clock control. See the [public API](../../frontend/projects/components/src/public-api.ts), [catalog](../design-system/components/notebook-view.html), [composition](../design-system/patterns/notebook.html) and [acceptance fixture](../../frontend/projects/components/src/lib/notebook-view/notebook-view.spec.ts).

## Child issues

- [x] [213 — Add numeric entry alongside existing Tutti form controls](213-cupola-numeric-field.md) (1 day)
- [x] [214 — Add suggestions, local date and time, files and destination selection](214-cupola-field-types.md) (3 days)
- [x] [215 — Add range sliders and palette swatches to the Tutti design system and library](215-cupola-visual-controls.md) (2 days)
- [x] [216 — Navigate an object tree and resize its pane](216-cupola-tree.md) (3 days)
- [x] [217 — Compose a resizable Tutti workspace and status strip](217-cupola-shell.md) (3 days)
- [x] [218 — Browse folders and preview selected objects](218-cupola-browse.md) (3 days)
- [x] [219 — Search objects and annotations from the workspace](219-cupola-search.md) (2 days)
- [x] [220 — Display live and fixed time with clocks and timers](220-cupola-time.md) (2 days)
- [x] [221 — Inspect and annotate selected items in Tutti panels](221-cupola-inspectors.md) (3 days)
- [x] [222 — Inspect streaming rows and configure table columns](222-cupola-table.md) (3 days)
- [x] [223 — Show latest values in tables and flowing columns](223-cupola-latest.md) (2 days)
- [x] [224 — Explore live plots with legends and a shared cursor](224-cupola-plots.md) (3 days)
- [x] [225 — Configure bar, scatter and series displays](225-cupola-charts.md) (3 days)
- [x] [226 — Add configurable dial and meter gauges](226-cupola-gauges.md) (2 days)
- [x] [227 — Compose conditions, filters and summary widgets](227-cupola-conditions.md) (3 days)
- [x] [228 — Arrange embedded views on a dashboard canvas](228-cupola-canvas.md) (3 days)
- [x] [229 — Compose flexible panes, tabs and safe linked views](229-cupola-layouts.md) (3 days)
- [x] [230 — Explore image history with annotations and orientation](230-cupola-imagery.md) (3 days)
- [x] [231 — Coordinate event tracks on a shared timeline](231-cupola-timeline.md) (3 days)
- [x] [232 — Review activities in plans, Gantt charts and time lists](232-cupola-plans.md) (3 days)
- [x] [233 — Capture notes and inspect embedded snapshots](233-cupola-notebook.md) (3 days)
- [x] [234 — Inspect faults and monitor operational indicators](234-cupola-operations.md) (3 days)

## Notes

This work supplies reusable UI for future screens. No existing user journey is being replaced. Keep the comparison current as each slice is implemented. Cover the shell, time conductor, plots, dashboard layouts, gauges, imagery, timeline and notebook patterns with realistic Tutti examples.
