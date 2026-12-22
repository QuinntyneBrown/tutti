# Plans, Gantt charts and time lists — Detailed design

## Purpose

Implements [L2-232](../../../specs/L2.md#l2-232-plans-gantt-charts-time-lists-and-activity-inspectors) for [Issue 232](../../../issues/232-cupola-plans.md) under Epic 212.

## Architecture

![Plans component overview](diagrams/plans.png)

- `plans-model.ts`: pure helpers (`computeTemporalState`, `computeActivityDurationMs`, `formatDuration`, `computePlanSummary`) guaranteeing consistent boundary classification (`now < start` => `upcoming`, `start <= now < end` => `current`, `now >= end` => `past`) across every view.
- `PlanView` (`tutti-plan-view`): groups activities by `group` over `TimeAxis` (Issue 231) with temporal/status labels and selectable activity bars.
- `GanttView` (`tutti-gantt-view`): renders per-activity rows with duration bars and inner percentage progress fill over `TimeAxis`.
- `TimeListView` (`tutti-time-list-view`): sortable (`start`, `duration`, `name`, `status`) and filterable (`all`/`past`/`current`/`upcoming` + text search) activity list that explicitly reports when the active selection is hidden by the active filter.
- `ActivityInspectorView` (`tutti-activity-inspector-view`): edits selected activity `status`, `durationMinutes` and `progress`, emitting `updateRequest` to the host; disables editing when `readOnly = true` and renders `updateError` cleanly when the host rejects an edit.
- `PlanMonitoringView` (`tutti-plan-monitoring-view`): reports execution and temporal counts alongside overall progress.

## Verification

- Acceptance test: `frontend/projects/tutti/src/app/plans.spec.ts` exercises all five views together through `@tutti/components`, testing host status/duration updates propagating across views, boundary timestamps, read-only mode, filtered-out selection notices and rejected updates.
