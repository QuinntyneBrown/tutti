# 430 — Keep Report Cards available across saved workflow upgrades

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

Restore automatic report updates after upgrading Tutti with older generated tasks. A single unreadable workflow must never prevent owners from seeing or refreshing other cards.

## Requirements

- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-309](../specs/L2.md#l2-309-jobs-without-classification-and-repository-visibility) — Jobs without classification
- [L2-335](../specs/L2.md#l2-335-workflow-report-cards) — Workflow report cards
- [L2-336](../specs/L2.md#l2-336-report-card-restarts) — Report card controls

## Design

[Report cards](../detailed-designs/workflows/report-cards/README.md) · [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — restore the existing report views
- [x] 4. N/A — no layout change
- [x] 5. N/A — no new component
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing with green `npm test`
- [x] 8. Requirement statuses, journeys and this issue's status updated and pushed to main

## Notes

### Incident and root cause

On 2026-12-30, Tutti 0.1.353 on Windows returned HTTP 500 for both `GET /api/workflows/report-cards` and the same request with `?controls=true`. The [public sites verification run](https://tutti.local/workflows/59a20100-848a-4fe4-9d05-4912bfa06649) had a saved Queued card at 05:04:46 UTC. At 05:18 UTC its workflow API showed five successful jobs and one running. The card still said Queued. This affected the whole list while workers continued executing.

1. Commit `d87542e7` ([345](345-job-repositories.md)) removed `Kind` from `WorkflowTaskItem`. The L2-309 migration in `Storage/NodeDatabase.cs` updated jobs and schedules but left `workflow_generators.tasks` intact. A read-only inspection found 148 task objects containing `kind` across 11 runs with 10 distinct parent IDs.
2. `WorkflowTaskStore.ForRun` (line 169) uses `WorkflowDefinition.Json`, which disallows unmapped properties. The recorded exception was `JsonException: The JSON property 'kind' could not be mapped to any .NET member contained in type 'Tutti.Node.Workflows.WorkflowTaskItem'.`
3. During initialization `WorkflowReports.Tick` calls `WorkflowStore.Recent(active: true)`. That method loads nested runs via `Get` before filtering them. The exception escapes before the per-run guard in `Refresh`. Initialization never completes. The scheduler repeatedly logs `Could not refresh workflow reports`, and `List` calls the same failing tick before reading existing snapshots.
4. Automatic failure filing watches job failures. This exception occurs in the reporting path and produces no failed job for that mechanism to capture.

### Required repair

- Add backward-compatible reading for persisted generated tasks only. Accept the retired task-level `kind` property on historical records. Preserve task order, IDs, dependencies, prompts, review state, ownership and retry history. Keep current submissions strict and preserve legitimate workflow card discriminators. Cover databases that already ran L2-309.
- Isolate unreadable run trees during discovery, periodic refresh and control lookup. Serve available snapshots even if one refresh fails. Retry affected runs and catch up automatically after recovery, without replaying jobs or duplicating artifacts. Log a bounded, deduplicated diagnostic with the affected run ID and failing field. Exclude prompts and secrets.
- Preserve database contents. Do not clear workflow history or require users to recreate runs.

### Regression tests and release checks

1. Seed a temporary database with an older nested generator whose task array contains `[{"title":"Inspect","kind":"task","prompt":"Check"}]`, a valid current run and an existing queued snapshot. Restart the coordinator. Reproduce the exception before the fix. Exercise an already upgraded database and a fresh upgrade, then restart a second time.
2. Verify both list requests return 200, existing cards load on desktop and tablet, and the valid card advances through running and completed states. Assert machine counts, grade, timestamps and controls, including automatic refresh without opening the page.
3. Add a genuinely malformed task in a separate tree. Verify healthy runs still refresh, the last good snapshot survives, diagnostics identify only the affected tree and repeated ticks do not flood logs. Repair the fixture and verify automatic recovery.
4. Verify strict new-input validation, normal nested workflows, unchanged job counts and no replay or data loss. Run the upgrade fixture in CI whenever the persisted task model or serializer changes.

### Implementation

Only the stored task reader recognizes the retired field. No database rewrite is needed. The coordinator discovers unregistered roots by ID, retries unreadable trees independently and omits unavailable controls. The scheduler and report reader share a diagnostic per affected run.

The schema 39 upgrade and both nested restart cases failed before the fix. All seven focused acceptance cases passed after the fix, including automatic recovery without reading the dashboard. A separate CI job runs these regressions on backend changes, preserving the fixed 371-case pre-push suite.
