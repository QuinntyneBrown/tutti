# Workflows page

## Overview

The *Workflows page* at `/workflows` is where the owner finds runs, templates and schedules. It has one tab for each kind and one for the score of unattended work. Rows sit in tables that can be searched, filtered, sorted and paged ([issue 321](../../../issues/321-workflows-tabs-and-tables.md)).

Status: implemented (issue 321). Later slices of [320](../../../issues/320-epic-clearer-workflows-page.md) add facts of runs and an overview.

## Description

The page used to be a mode of `WorkflowPage`, the editor. It is now a component of its own, so the editor no longer loads lists. App parts live in `frontend/projects/tutti/src/app/workflows/`.

- `workflows-page/` (`WorkflowsPage`) holds the lists, what the owner chose, the tabs, the filter bar and the footer. It gives each table one page of sorted rows.
- `workflow-run-table/`, `workflow-template-table/` and `workflow-schedule-table/` draw the rows. The template table owns its menu and the delete question. The schedule table owns the stop question. Each reports what changed with an output, and the page removes the row.
- `workflow-list.ts` holds the pure rules: names, who needs the owner, filters, search, sorting and day names. It has unit tests.
- `WorkflowFiles` uploads and downloads as before. `WorkflowScore` fills the Unattended work tab.

The library gains `tutti-run-status`, `th[tutti-sort-header]`, a count on `tutti-tabs` and the `stack` input of `tutti-table`.

### Titles

A run has one title, such as `Harbour · Visual research`. The page splits it at the first ` · `: the project is `Harbour` and the name is `Visual research`. It drops Markdown marks at the start of a title and shows its first line. The stored title doesn't change, and nothing new is stored.

### Needs you

A run needs the owner when it is paused, has an open pause beside other work, or waits for a review. A failed run needs the owner only while it is the newest run with its title, so a later run clears it without an action.

### Reading the lists

Runs, templates, loops and schedules are four requests. Each keeps its own result, so one failure affects only its own tab. A list that was read stays on screen when a later read fails, under a message with **Try again**. Runs, loops and schedules are read every 3 seconds while work is active or something is scheduled. A new read starts only when all three have ended.

### The address

The choices live in a signal, and the page writes them to the query string. Defaults are left out, and unknown values become the default. A tab change adds a history entry. Typing, filters, sorting and pages replace the current one, so Back leaves the page in one step from a filtered list. The page reads the address again only after Back or Forward. Otherwise a slow navigation could put an older search back while the owner types.

### Focus

After **Clear filters** the search box has the focus. When a row is deleted or stopped its button is gone, so the tab's panel takes the focus.

### Limits

The node returns the newest 100 runs. The footer says so, and search does not look beyond them.

**Testing.** `workflow-list.spec.ts` covers the rules. `e2e/workflows-page.spec.ts` covers each acceptance criterion with a fixed clock, at 320 px and 1280 px with axe in both themes.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|-------|--------------|-------------|
| `L2-293` | `L1-026` | The Workflows page shows runs, templates and schedules in tabs and tables that the owner can search, filter, sort and page through. |
| `L2-100` | `L1-026` | Schedules of workflows are listed and stopped on the Schedules tab. |

## Diagrams

The context view shows who uses the page.

![C4 context view of the Workflows page](diagrams/c4-context.png)

The container view shows that the page uses endpoints that already exist.

![C4 container view of the Workflows page](diagrams/c4-container.png)

The component view separates the page, its tables and the rules.

![C4 component view of the Workflows page](diagrams/c4-component.png)

The class view shows what flows between them.

![Class structure of the Workflows page](diagrams/class.png)

The sequence shows independent reads, a filter kept in the address and a refresh.

![Reading and filtering the Workflows page](diagrams/sequence.png)
