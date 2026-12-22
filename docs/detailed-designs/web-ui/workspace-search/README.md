# Search objects and annotations

## Overview

A workspace can contain several kinds of objects. An annotation is a note on one object. Searching for “invoice” can find both a job and a note about its totals. The user can open either match in a single action. The host is the application that supplies the results and opens the destination. [Issue 219](../../../issues/219-cupola-search.md) adds this capability to the shared library. The job board retains its local filter.

## Description

- `WorkspaceSearch` in `@tutti/components` composes the [TextField and List](../../../design-system/patterns/data-tables-and-lists.html#workspace-search) primitives. The host binds a required `WorkspaceSearchProvider` callback. It accepts a trimmed term and an `AbortSignal` and returns a promise of authorised results. The library has no router, service or storage dependency.
- A nonblank edit starts a new Angular resource request. The loader waits 250 ms before invoking the host. A new edit, dismissal, provider change or destruction invalidates the request and cancels outstanding work. The resource discards obsolete resolutions and failures even if the provider ignores cancellation. Pending, no matches and failure appear as polite status messages. Errors remain private.
- `WorkspaceSearchResult` distinguishes objects by `kind: 'object'`, `id` and `name`, and notes by `kind: 'annotation'`, `id`, `text` and `objectId`. A computed list places objects first, preserving provider order within each kind. Angular interpolates the original text before, inside and after a literal case-insensitive match. The row shows the target ID and kind, including when the same object occurs twice.
- The native search input retains focus. The component associates it with the listbox and active option after rendering because TextField exposes no popup attributes. IDs belong to the instance. The first result starts active. Arrow keys clamp the index and scroll the active row into view. Pressing the pointer keeps focus until click. Click and Enter clear the search and emit the original result through `chosen`. The host opens the object with the annotation ID where applicable. Escape and blur dismiss the panel and retain the term. Refocus starts a fresh search.
- The [catalog](../../../design-system/components/workspace-search.html) shows both themes. The panel follows field width, wraps unbroken text and scrolls vertically. A Signal edge indicates selection. Reduced motion requires no extra animation.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-114](../../../specs/L2.md#l2-114-workspace-search) | L1-012 | A workspace can offer search through the shared component library. The host controls access, supplies matches and opens the chosen object or annotation. |
| [L2-055](../../../specs/L2.md#l2-055-responsive-layouts) | L1-018 | Every page works from 320 px to 2560 px wide without horizontal scrolling of the page. |
| [L2-056](../../../specs/L2.md#l2-056-accessibility) | L1-018 | The UI meets WCAG 2.2 AA in light and dark themes. |

## Diagrams

The interaction stays inside a single Angular application. The component view includes the user and host boundary because separate context and container views show the same two participants.

![Workspace search components](diagrams/c4-component.png)

The host callback and the chosen event share one result type.

![Search contract](diagrams/classes.png)

An edit invalidates earlier work before the next provider call. Only the current request can publish rows or feedback.

![Provider requests and dismissal](diagrams/search.png)

The host opens a result only after an explicit choice.

![Keyboard and pointer choice](diagrams/choose.png)
