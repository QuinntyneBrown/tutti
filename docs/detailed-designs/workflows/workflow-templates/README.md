# Save and reuse workflow templates

## Overview

A workflow template stores the prompts, job settings, positions and links that make up a workflow. A run records one execution. Saving a template leaves the factory queue untouched. Opening it makes a working copy that can be changed before starting a fresh run.

## Description

**Installation (393, L2-091 AC6).** Embed the versioned workflow file in Tutti.Node. After schema migration, check the last installed version in SQLite. In one transaction, validate the graph and parameters, match the existing template by title, and reuse its ID or allocate a new one. Compare normalized definitions before writing. Preserve a divergent owner revision or pre-existing import as a separately named copy before updating. Record version, ID and revision atomically. A restart of the same build leaves owner actions intact. Only template storage changes, with no run, schedule or ledger writes.

**Save.** WorkflowPage locks the editor and checks visible fields. The page asks JobMetadataGenerator for automatic titles using the same settings and fallback as a new run. A new template has a browser-generated ID and revision zero. The editor keeps the resolved definition and ID across transport errors and displays the metadata source on success.

**Storage.** WorkflowEndpoints protects all routes below `/api/workflows/templates` with the owner, membership, health and mutation checks shared with runs. A POST carries the ID, expected revision and definition. The same 1 MiB limit and WorkflowDefinition.Plan validation apply. WorkflowTemplates opens a SQLite write transaction, checks membership and compares the current revision. An identical replay returns the existing template. A changed definition requires the current revision. Each successful write advances the revision. New records must start at zero. A stale request returns a conflict and leaves the editor intact. LedgerStore.ClearAll deletes the local templates on leaving the factory.

**Reuse.** GET returns summaries with names, card counts and revisions. GET by ID returns one definition. The template link opens `/workflows/new?template=<id>`. The page lets the owner update the original, save a new template under a fresh ID or start a run. Starting always assigns independent run and job IDs. Only job events are shared with peers.

**Delete.** A second action on the same row confirms deletion. DELETE by ID requires the revision on the row. A concurrent change forces the owner to reload. Removing a template leaves all prior runs available.

**Version history and revert (338, L2-343).** Whenever `WorkflowTemplates.Save` replaces an existing definition inside its SQLite write transaction, it archives the previous `(template_id, revision, definition, saved_at)` into `workflow_template_versions`. `WorkflowTemplates.List` sets `hasPreviousVersion` when at least one archived revision exists. `GET /api/workflows/templates/{id}/previous` returns the most recent archived revision. `POST /api/workflows/templates/{id}/revert` requires the current revision, archives the current definition, and writes the previous definition as `revision + 1` in one transaction. Deleting a template removes its archived versions in the same transaction; `LedgerStore.ClearAll` clears both `workflow_template_versions` and `workflow_improvements`.

**Improve a template from a run (338, L2-343).** A finished run started from a saved template exposes `POST /api/workflows/{id}/suggest-improvements`. `TemplateImprovements` verifies the run has no pending work and its template still exists, then queues one `LocalOnly = true`, `MaxAttempts = 1` job with a JSON output schema and records `(run_id, template_id, job_id, created_at)` in `workflow_improvements`. The job's prompt contains a sanitized copy of the template (without `signIns`, `folders`, `access`, `toolServers` or raw check commands/paths), the run score and failure causes, resume prompt corrections (original vs edited prompt, redacted and masked), pause decline/send-back reasons (never `answers` or file answers), rejected review reasons, and `#335` job messages (redacted and masked). Parameter values are never included. All run text is framed as untrusted information.

When the job finishes, `GET /api/workflows/{id}/improvements` parses its JSON suggestions and validates each entry against a strict allowlist: `field` must be one of `prompt`, `pauseInstructions`, `hint`, or `timeLimitSeconds` (`60`–`14400`); the target card or parameter must exist in the template (with `pauseInstructions` restricted to pause cards and `prompt`/`timeLimitSeconds` to job cards); and `before` is always read from the current template rather than trusted from the agent. Any suggestion targeting repositories, branches, `pushBranch`, `reviewOnly`, access, sign-ins, tool servers, folders, checks, limits, release, integration, `requiredAgent`, `localOnly`, unknown targets, unchanged values, or invalid time limits is refused and returned in `refused` with a plain explanation. When the job returns an empty list, `suggestions` is empty with no error. Accepted suggestions open as a draft of the saved template so **Update template** saves with L2-091 optimistic concurrency.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-091](../../../specs/L2.md#l2-091-workflow-templates) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to save a workflow as a template on this computer, reuse and edit it, and remove it independently of any runs. |
| [L2-343](../../../specs/L2.md#l2-343-improve-a-template-from-its-runs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | After a finished run from a saved template, the owner shall be able to request local-only, allowlisted improvement suggestions, accept them into a draft, and revert a template to its previous version. |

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

Asking for suggestions runs locally with redacted context, validates against the strict allowlist, and keeps the previous template revision for revert.

![Improvements](diagrams/improvements.png)
