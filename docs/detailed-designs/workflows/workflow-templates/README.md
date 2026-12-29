# Save and reuse workflow templates

## Overview

A workflow template stores the prompts, job settings, positions and links that make up a workflow. A run records one execution. Saving a template leaves the factory queue untouched. Opening it makes a working copy that can be changed before starting a fresh run.

## Description

**Installation (393, L2-091 AC6).** Embed the versioned workflow file in Tutti.Node. After schema migration, check the last installed version in SQLite. In one transaction, validate the graph and parameters, match the existing template by title, and reuse its ID or allocate a new one. Compare normalized definitions before writing. Preserve a divergent owner revision or pre-existing import as a separately named copy before updating. Record version, ID and revision atomically. A restart of the same build leaves owner actions intact. Only template storage changes, with no run, schedule or ledger writes.

**Save.** WorkflowPage locks the editor and checks visible fields. The page asks JobMetadataGenerator for automatic titles using the same settings and fallback as a new run. A new template has a browser-generated ID and revision zero. The editor keeps the resolved definition and ID across transport errors and displays the metadata source on success.

**Storage.** WorkflowEndpoints protects all routes below `/api/workflows/templates` with the owner, membership, health and mutation checks shared with runs. A POST carries the ID, expected revision and definition. The same 1 MiB limit and WorkflowDefinition.Plan validation apply. WorkflowTemplates opens a SQLite write transaction, checks membership and compares the current revision. An identical replay returns the existing template. A changed definition requires the current revision. Each successful write advances the revision. New records must start at zero. A stale request returns a conflict and leaves the editor intact. LedgerStore.ClearAll deletes the local templates on leaving the factory.

**Reuse.** GET returns summaries with names, card counts and revisions. GET by ID returns one definition. The template link opens `/workflows/new?template=<id>`. The page lets the owner update the original, save a new template under a fresh ID or start a run. Starting always assigns independent run and job IDs. Only job events are shared with peers.

**Delete.** A second action on the same row confirms deletion. DELETE by ID requires the revision on the row. A concurrent change forces the owner to reload. Removing a template leaves all prior runs available.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-091](../../../specs/L2.md#l2-091-workflow-templates) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to save a workflow as a template on this computer, reuse and edit it, and remove it independently of any runs. |

## Diagrams

![Deployment transaction](diagrams/install.png)

The owner names a workflow with the same controls used for jobs.

![Context](diagrams/c4-context.png)

The originating computer retains the definition.

![Containers](diagrams/c4-container.png)

The template store and workflow service share a validator.

![Components](diagrams/c4-component.png)

A revision belongs to the saved definition.

![Structure](diagrams/class.png)

A save reuses draft validation and stops at the local database.

![Save](diagrams/sequence-save.png)

The copy has no link to a previous execution.

![Reuse](diagrams/sequence-reuse.png)

Removing a template requires confirmation and the revision that was shown.

![Delete](diagrams/sequence-delete.png)
