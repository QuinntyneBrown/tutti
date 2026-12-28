# 355 — Preserve model tier across templates, files, schedules, tasks and recovery

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Ensure workflow and step model tiers round-trip cleanly through saved templates, workflow JSON uploads/downloads, scheduled workflows, generated task-list jobs, review/repair jobs, and resumed workflow runs. Part of [348](348-epic-model-tiers.md).

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Workflow templates
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-098](../specs/L2.md#l2-098-upload-and-download-workflows) — Upload and download workflows
- [L2-313](../specs/L2.md#l2-313-select-a-model-tier-on-a-workflow-and-its-steps) — Select a model tier on a workflow and its steps

## Design

- [Workflow templates](../detailed-designs/workflows/workflow-templates/README.md)
- [Workflow files](../detailed-designs/workflows/workflow-files/README.md)
- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, backend workflow persistence and orchestration only
- [x] 4. HTML mocks match the design — N/A, no UI changes
- [x] 5. Design system updated — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Dependencies
- Depends on [354](354-workflow-model-tier-planning.md).

### Implementation scope
- **Generated task lists** (`backend/src/Tutti.Node/Workflows/WorkflowTasks.cs`, `Queue`, around line 240):
  - Copy `ModelTier = parent.Draft.ModelTier` onto every child `JobDraft` created from a task list so generated tasks run on the same tier as their generator card (just like `LocalOnly`, `RequiredCapabilities`, `Repository`, and `PushBranch`).
- **Reviewed issue graphs** (`backend/src/Tutti.Node/Workflows/IssueReview.cs`, around line 209):
  - Copy `ModelTier = parent.Draft.ModelTier` onto generated work, review, verification, and integration `JobDraft`s.
- **Templates & workflow files** (`WorkflowTemplates.cs`, `WorkflowFileEndpoints.cs`):
  - Verify `POST /api/workflows/templates` and `GET /api/workflows/templates/{id}` preserve `modelTier` on definitions and cards, and existing templates without `modelTier` still load cleanly.
  - Verify `POST /api/workflows/download`, `GET /api/workflows/{id}/download`, `GET /api/workflows/templates/{id}/download`, and `POST /api/workflows/upload` (`tutti.workflow` v1) preserve `modelTier` when set, omit it when null, and reject invalid `modelTier` values on upload.
- **Schedules, loops, repairs & resumes** (`WorkSchedules.cs`, `WorkflowProgress.cs`, `WorkflowRecovery.cs`):
  - Verify scheduled workflows (`POST /api/schedules`), loop repeats, automatic repair jobs (`broken.Draft with { ... }`), and owner-resumed runs (`POST /api/workflows/{id}/resume`) all preserve `ModelTier`.
- Add focused acceptance tests covering each of these six persistence/orchestration paths.

### Out of scope for this slice
- Client API workflow start overrides and CLI flags (see [357](357-client-and-cli-start-workflow-tier.md)).
- UI changes (see [361](361-workflow-editor-default-tier.md)–[364](364-tablet-workflow-start-model-tier.md)).
