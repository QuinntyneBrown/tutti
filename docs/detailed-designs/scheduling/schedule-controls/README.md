# Schedule jobs and workflows

## Overview

A schedule defers a launch until a chosen local date and time. The owner can schedule a job from New job or an entire graph from a workflow draft. Schedules on either page shows pending work on this computer. Existing workflow loops continue to use their own controls.

## Description

ScheduleFields uses a switch, native date and time fields and a repeat selector. A local time converted to a Date must round-trip to the entered fields. This rejects a missing hour in spring. An ambiguous first time uses the earlier offset. The request sends an ISO instant, with 3600 seconds for hourly work or the browser time zone for weekly work. Once omits both. The node remains authoritative about the deadline.

NewJobDialog keeps automatic naming and validates dependencies. WorkflowPage prepares the same graph as an immediate run. WorkflowParameterDialog reviews inputs before final submission. Only launch actions read timing. The owner API accepts the graph and values without a run ID. No automatic retries occur after a failed POST because the response may have been lost after a successful write.

SchedulesDialog loads summaries on demand. Refresh reloads them in deadline order. An inline confirmation keeps the selected entry visible. A successful DELETE or an already absent entry removes the row. Other failures keep the confirmation available for retry. Closing restores focus to the opener.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-100 | L1-028 | Owners shall be able to schedule jobs and workflows and manage pending launches from the app. |
| L2-316 | L1-006 | New job reuses `ScheduleFields`, `WorkflowParameterDialog` (`kind="job"`) and `WorkflowWizard` (`kind="job"`) to schedule templated jobs. |

## Diagrams

The owner manages launches in Tutti.

![Context](diagrams/context.png)

The browser calls the originating node.

![Containers](diagrams/container.png)

Both editors use the same timing controls.

![Components](diagrams/component.png)

The form produces timing fields and the dialog reads summaries.

![Classes](diagrams/classes.png)

A workflow can require input review before launch.

![Create](diagrams/create.png)

Stopping affects future launches only.

![Manage](diagrams/manage.png)
