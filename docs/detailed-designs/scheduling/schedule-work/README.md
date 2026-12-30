# Schedule work

## Overview

A schedule holds a job or a workflow until its first deadline. The computer that saved it checks for due work even with the browser closed. A late check covers one occurrence. A busy run consumes the deadline without starting another copy.

## Description

The owner posts JSON to `/api/schedules` using the same session and CSRF protection as workflow launches. For example, this job starts on Christmas morning in Toronto.

```json
{
  "startAt": "2027-12-25T09:00:00-05:00",
  "job": {"title":"Holiday report","prompt":"Review open items"}
}
```

Add `"everySeconds":3600` for hourly work. For Mondays at nine, choose `"startAt":"2027-01-04T09:00:00-05:00"` and `"weeklyZone":"America/Toronto"`. The first instant determines the weekday and time in that zone. Weekly repeats skip missing local times and choose the earlier instant during a clock rollback. A workflow uses `definition` and optional `values` from a workflow launch in place of `job`. A templated job uses `jobTemplate` (a `JobTemplateDefinition`) and optional `values` and `templateId` in place of `job`, resolving parameters via `WorkflowParameters.ResolveJob` at validation and launch time and storing `kind: "job"`. Omit embedded loops. The node assigns each occurrence its own identity.

GET on the same path lists pending entries in deadline order. DELETE on `/api/schedules/{id}` removes a schedule. A stop that races a launch takes effect in SQLite commit order. A missing row aborts the launch transaction. Factory reset clears the table.

WorkSchedules stores a validated snapshot and indexes the next UTC deadline. WorkflowService checks due rows from WorkflowScheduler. It checks all previous jobs and generated tasks for unfinished work, even if a sibling failed. LocalLedger.RecordBatch commits new jobs, workflow records and the deadline change together. A failed transaction leaves the deadline available for retry.

### Monthly schedules (L2-341)

`ScheduleRequest` accepts optional `monthlyZone` (IANA/system time zone ID) and `monthlyRule` (`"day"` or `"weekday"`), stored in nullable columns `monthly_zone` and `monthly_rule` on `work_schedules` so existing schedules remain untouched. At most one recurrence mode (`everySeconds`, `weeklyZone`, `monthlyZone`) may be set; conflicts return `400`.

- `"day"` repeats on the start date's day-of-month, clamping days 29, 30 and 31 to the last day of shorter months.
- `"weekday"` repeats on the start date's nth weekday (1–5), clamping a 5th weekday to the last matching weekday of months that only have four.
- DST handling reuses L2-099 rules: skip invalid spring-forward local times and choose the earlier (maximum) offset for ambiguous fall-back times.
- After downtime over multiple months, `Next(now)` jumps strictly past `now` so the schedule fires at most once and sets the correct next month.

![Monthly schedules](diagrams/monthly.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-099 | L1-028 | The owner API shall schedule a standalone job or complete workflow for a future instant with optional recurrence. |
| L2-315 | L1-028 | The owner API shall schedule standalone templated jobs through `/api/schedules` using the same pipeline. |
| L2-341 | L1-028 | Monthly schedules repeat by date or nth weekday with clamping, L2-099 DST rules, single catch-up and conflict validation. |

## Diagrams

The owner controls deadlines on the originating node.

![Context](diagrams/context.png)

The node keeps pending inputs in its local database.

![Containers](diagrams/container.png)

The deadline check shares the workflow dispatch path.

![Components](diagrams/component.png)

Each saved request supplies one recurrence rule at most.

![Classes](diagrams/classes.png)

Saving and listing omit private input values from responses.

![Manage schedules](diagrams/manage.png)

A due check advances busy schedules without dispatch.

![Launch work](diagrams/launch.png)
