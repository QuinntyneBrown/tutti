# Workflows page

## Overview

The *Workflows page* at `/workflows` is where the owner finds runs, templates and schedules. It opens on an overview of what needs the owner. It has one more tab for each kind and one for the score of unattended work. Rows sit in tables that can be searched, filtered, sorted and paged ([issue 321](../../../issues/321-workflows-tabs-and-tables.md)).

Status: implemented (issues 321 to 323, epic [320](../../../issues/320-epic-clearer-workflows-page.md)).

## Description

The page used to be a mode of `WorkflowPage`, the editor. It is now a component of its own, so the editor no longer loads lists. App parts live in `frontend/projects/tutti/src/app/workflows/`.

- `workflows-page/` (`WorkflowsPage`) holds the lists, what the owner chose, the tabs, the filter bar and the footer. It gives each table one page of sorted rows.
- `workflow-overview/` draws the sections of the first tab from the same lists, and dismisses failures.
- `workflow-find/` is the dialog **Find or start**, with upload and a blank workflow.
- `workflow-run-table/`, `workflow-template-table/` and `workflow-schedule-table/` draw the rows. The template table owns its menu and the delete question. The schedule table owns the stop question. Each reports what changed with an output, and the page removes the row.
- `workflow-list.ts` holds the pure rules: names, who needs the owner, filters, search, sorting and day names. It has unit tests.
- `WorkflowFiles` uploads and downloads as before. `WorkflowScore` fills the Unattended work tab.

The library gains `tutti-run-status`, `th[tutti-sort-header]`, a count on `tutti-tabs` and the `stack` input of `tutti-table`.

### Titles

A run has one title, such as `Harbour · Visual research`. The page splits it at the first ` · `: the project is `Harbour` and the name is `Visual research`. It drops Markdown marks at the start of a title and shows its first line. The stored title doesn't change, and nothing new is stored.

### Needs you

A run needs the owner when it is paused, has an open pause beside other work, or waits for a review. A failed run needs the owner only while it is the newest run of its workflow, so a later run clears it without an action. Runs are of one workflow when they have the same template, or the same title when they have none.

The owner can also dismiss a failure. `POST /api/workflows/{id}/dismiss` stores the time in `workflow_runs.dismissed_at`, so it counts on every device. The list compares it with the end of the failed step. If that step failed again later, for example after **Resume**, the failure is back without anything having to clear the mark. An open pause still needs the owner when a failure beside it was dismissed.

### Overview

The overview makes no requests of its own for lists. It shows the newest things from the lists that the page has read already, and each section waits for, or fails with, its own list. Its buttons to the other tabs add a history entry, so Back returns to the overview. The button of a paused run says **Open step**, not Continue, because it only opens the run. The answer is given there.

### Find or start

The page listens for ⌘K and Ctrl+K. It leaves the shortcut alone while any dialog is open, which it knows from the library's `OpenDialogs`. Results are links in two lists, not a combobox: Tab, the arrow keys and Enter all work, and a link can open in a new tab. The search covers what the page has read, so runs older than the newest 100 are not found. **New workflow** opens the same dialog, because most new work starts from a template. A blank workflow is one step further away than before.

### Facts about each run

`WorkflowFacts` in `backend/src/Tutti.Node/Workflows/` adds to the list of runs how many jobs ended, when the last one ended, and the step that waits or failed with its cause ([L2-294](../../../specs/L2.md)). It works them out from the ledger while it reads the list. They are therefore also right for old runs, and nothing can go out of step.

- **Progress and end** come from one query over all listed runs. It follows nested runs and task lists, and reads only each job's status and end. The end is the last job's, as in the run score ([L2-269](../../../specs/L2.md)), so both show the same time.
- **The step** needs the definition, so it is looked up only for runs that failed or wait. A failed step that the run went on without has the status *Skipped* and is passed over. For a nested run the search goes on inside it.
- **The template** can't be worked out later, so a run stores it in `workflow_runs.template_id`. The browser sends it when the draft came from a template or from a copy of a run that had one. A schedule keeps it in its request, a loop passes it on to each repeat, and a client's start always knows it. There is no foreign key, because runs outlive their template.

The browser turns causes into words with the run score's `causeLabel`, and counts the time of a run that goes on from its own clock.

### Reading the lists

Runs, templates, loops and schedules are four requests. Each keeps its own result, so one failure affects only its own tab. A list that was read stays on screen when a later read fails, under a message with **Try again**. Runs, loops and schedules are read every 3 seconds while work is active or something is scheduled. A new read starts only when all three have ended.

### The address

The choices live in a signal, and the page writes them to the query string. Defaults are left out, and unknown values become the default. A tab change adds a history entry. Typing, filters, sorting and pages replace the current one, so Back leaves the page in one step from a filtered list. The page reads the address again only after Back or Forward. Otherwise a slow navigation could put an older search back while the owner types.

### Focus

After **Clear filters** the search box has the focus. When a row is deleted or stopped its button is gone, so the tab's panel takes the focus.

### Workflow default model tier and per-step overrides (L2-313 AC4–AC5)

In the Workflow editor (`WorkflowPage`), the readiness bar includes a **Model tier** selector (`Default`, `Frontier`, `Deep Work`, `Balanced`, `Fast`) beside **Required agent**. It initializes from loaded templates, uploaded `.workflow.json` files, or copied runs (**Use as draft**), and is included in `WorkflowDefinition.modelTier` (omitted when `Default`) for readiness checks, runs, schedules, wizard launches, template saves/updates, and downloads. Existing runs display the chosen workflow tier read-only above the graph.

Each job or loop card's details panel includes a card-level **Model tier** `tutti-select` (`Inherit (<workflow tier or Default>)`, `Frontier`, `Deep Work`, `Balanced`, `Fast`) that sets `card.modelTier` (or clears it to `undefined` when set back to Inherit). Pause and nested workflow cards hide the control, and existing runs show a card's override read-only. On the canvas (`WorkflowCanvas`), job and loop cards with an explicit `card.modelTier` render a compact `.workflow-card__tier` tag so mixed-tier workflows are scannable at a glance.

### Limits

The node returns the newest 100 runs. The footer says so, and search does not look beyond them.

**Testing.** `e2e/workflows-overview.spec.ts` covers the overview and the dialog. `WorkflowFactTests` covers the facts on a real node with scripted agents, and `e2e/workflow-facts.spec.ts` how they show. `workflow-list.spec.ts` covers the rules. `e2e/workflows-page.spec.ts` covers each acceptance criterion with a fixed clock, at 320 px and 1280 px with axe in both themes.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|-------|--------------|-------------|
| `L2-293` | `L1-026` | The Workflows page shows runs, templates and schedules in tabs and tables that the owner can search, filter, sort and page through. |
| `L2-294` | `L1-026` | The Workflows page says how far each run is, how long it took, and why it waits or failed. |
| `L2-295` | `L1-026` | The Workflows page opens on what needs the owner, what is running and what just finished. |
| `L2-296` | `L1-026` | The owner finds or starts a workflow from the keyboard. |
| `L2-100` | `L1-026` | Schedules of workflows are listed and stopped on the Schedules tab. |
| `L2-313` | `L1-026` | AC4–AC5. Workflow editor exposes workflow-level default **Model tier**, per-card **Model tier** override on job/loop cards (hidden on pause/nested cards), and a canvas tier tag on overridden cards. |

## Diagrams

The context view shows who uses the page.

![C4 context view of the Workflows page](diagrams/c4-context.png)

The container view shows that the page uses endpoints that already exist.

![C4 container view of the Workflows page](diagrams/c4-container.png)

The component view separates the page, its tables and the rules.

![C4 component view of the Workflows page](diagrams/c4-component.png)

The class view shows what flows between them.

![Class structure of the Workflows page](diagrams/class.png)

The first sequence shows independent reads, a filter kept in the address and a refresh.

![Reading and filtering the Workflows page](diagrams/sequence.png)

The second sequence shows where the facts of a run come from.

![Facts about each run](diagrams/sequence-facts.png)
