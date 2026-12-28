# Workflow files

## Overview

A workflow file carries a reusable definition between Tutti computers. The definition describes a graph of job cards, the instructions for each job, and the values that the owner can supply at launch. A template stores that definition on one node. A run records the jobs created from it. Files produced during execution remain [job artifacts](../../jobs/job-artifacts/README.md).

The owner downloads a template, a draft or the workflow behind a run. Opening a file starts a new draft. The owner reviews the job instructions and side effects before deciding whether to keep or run the draft.

## Description

Version 1 uses a UTF-8 JSON object with three fields. The `format` string is `tutti.workflow`, `version` is the number 1 and `definition` holds a `WorkflowDefinition`. Card IDs are local to the graph. Coordinates, predecessor IDs, prompts, repository options, optional workflow and per-card `modelTier` (L2-313 AC2), loop settings, task generation and both scopes of parameters travel with the cards. The [shared examples](../../../workflows/README.md) use this format.

`WorkflowFileEndpoints` sits inside the owner-only workflow route group. The node checks the session, storage and factory membership. The existing request protection applies to both POST routes. The transfer uses the current node. It creates no database rows, ledger entries or working files.

| Route under `/api/workflows` | Input | Output |
|---|---|---|
| `GET /templates/{id}/download` | Template ID | Current saved definition as a file |
| `GET /{id}/download` | Run ID | Original workflow as a file |
| `POST /download` | Draft definition | Validated definition as a file |
| `POST /upload` | Raw workflow file | Validated definition for the editor |

`WorkflowTemplates.Get` loads the current template. `WorkflowStore` resolves a repeated run through its original run ID. It reads the original source when parameters exist. Otherwise it reads the original definition. This preserves placeholders even when a repeat runs just one branch with expanded prompts. A missing record returns 404.

Automatic naming at launch uses expanded prompts. A title can therefore contain a private input even when the underlying prompt still has a placeholder. For a parameterized run the store checks for a saved template identical to the source. Without a match, the writer derives the file title and card labels from the first lines of the unexpanded prompts. It leaves the stored run unchanged.

The node limits incoming bodies to 1 MiB. The file reader rejects unknown or duplicate fields, invalid JSON, unsupported versions and missing required fields. `WorkflowDefinition.Plan` checks the entire graph and job settings. `WorkflowParameters.Validate` checks each scope and prompt reference. A malformed definition returns 400. An oversized upload returns 413.

The writer formats the file for reading, omits nulls and falls back to compact JSON near the size limit. It uses a bounded filename derived from the title with a fixed `.workflow.json` suffix. The response disables caching and content sniffing. The definition includes literal text and defaults. Owners should review titles, prompts, repository addresses and defaults before sharing.

The Angular `WorkflowPage` accepts a single JSON file through the native chooser. It sends the original bytes so duplicate properties remain detectable. The router passes the validated definition in memory to the new editor. The URL, browser history state and local storage carry no file contents. The editor shows the supplied titles regardless of automatic naming preferences.

The owner can edit the draft, use Save as template to create an independent copy or use Run workflow to supply values and launch jobs. Leaving the editor discards the unsaved draft. The file has no template ID or revision. A matching title grants no update rights.

`WorkflowTemplates` offers a download next to each template link. The editor submits its current definition without requesting launch values. A run downloads the source by ID. The browser saves the returned attachment through a temporary object URL and releases it. A transfer error leaves the original page available for a retry.

At widths below 360 px the template row reduces spacing around the actions. When a resize puts the selected card outside the canvas, `WorkflowCanvas` scrolls to reveal it. Its coordinates in the file stay unchanged.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| `L2-098` | `L1-026` | The owner shall be able to move a workflow between computers using a versioned JSON file. Opening a file must be safe to cancel. |

## Diagrams

The owner controls when the file moves to another computer.

![C4 context for workflow files](diagrams/c4-context.png)

The browser handles the local file. The node checks access and reads saved definitions.

![C4 container for workflow files](diagrams/c4-container.png)

All four routes use the same definition checks and owner protection.

![C4 component for workflow files](diagrams/c4-component.png)

Only the file and its definition cross the file boundary. A card can declare local parameters alongside shared workflow parameters.

![Class for workflow files](diagrams/class.png)

A saved template, a run and a draft supply the same kind of graph. Only the saved forms require storage reads.

![Sequence download for workflow files](diagrams/sequence-download.png)

Upload ends at review. The owner decides separately whether to save or launch.

![Sequence upload for workflow files](diagrams/sequence-upload.png)
