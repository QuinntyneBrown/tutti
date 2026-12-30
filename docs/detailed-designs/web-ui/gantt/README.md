## Overview
A job can run more than once on different computers. The factory Gantt chart shows each recorded execution attempt on a shared clock. Time in the queue consumes no bar.

## Description
Jobs links to the guarded Angular GanttPage. Presets follow the clock. Local date inputs and panning fix the window. Zoom changes its duration. PageLayout owns full screen so the chart stays mounted. Selecting a bar reveals the original times and job link.

GET /api/gantt accepts ISO timestamps from and to. The owner receives a snapshot time, an incomplete flag and attempts with job and computer identities, title, status, start and nullable finish. Invalid ranges return 400. LedgerStore filters candidate jobs by lifetime and replays their transitions through JobReducer in a read transaction. A requeue closes the prior run. Snapshots retain only final times. GanttView clips overlapping bars to the half-open window. An empty response differs from a retryable failure. No scheduling state changes.

## Requirements
| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-326 | L1-012 | Owners can open a live Gantt chart from Jobs and inspect recorded execution attempts. |

## Diagrams
The owner views the factory.
![Context](diagrams/context.png)

The browser reads from the local node.
![Containers](diagrams/containers.png)

The endpoint projects accepted events.
![Components](diagrams/components.png)

The page groups attempts by computer.
![Classes](diagrams/classes.png)

A moving window refreshes while selected attempts retain their identities.
![Read history](diagrams/history.png)

The browser controls full screen.
![Expand and inspect](diagrams/inspect.png)

### Slot history

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-327 | L1-017 | Record per-factory capacity and occupancy from worker observations. |

Sample eligible and occupied slots every 10 seconds. Persist runs of equal observations by factory and node. Stop coverage at the last sample on restart. Clip each period to the requested window and sum slot seconds before division.

![Slot history](diagrams/416.png)

### Duration estimates

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-328 | L1-017 | Estimate job durations from successful executions. |

Index historical successes by machine, job title, repository and agent requirements. Use the most specific nonempty group. Subtract elapsed time and label fallback estimates with their source.

![Duration estimates](diagrams/417.png)

### Queue forecast

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-329 | L1-017 | Project running and pending jobs into eligible worker slots without dispatch. |

Seed worker slots with current runs. At each release, select the highest priority ready job compatible with a free machine. Return slot intervals, duration evidence and unresolved blockers. The simulation has no ledger writer.

![Queue forecast](diagrams/418.png)

### Workflow projection

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-330 | L1-017 | Include workflow graphs and scheduled occurrences in the forecast. |

Generate synthetic occurrences only within the horizon and resolve nested step identifiers before scheduling. Keep pauses and uncertain dependencies blocked. Bound expansion, indicate truncation and never advance a schedule.

![Workflow projection](diagrams/419.png)

### Idle capacity

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-331 | L1-017 | Identify gaps and additional work needed on each computer and across the factory. |

Clip each slot to the horizon and measure uncovered intervals. Compute fleet ratios from sums. Report unknown exhaustion for unresolved work and link back to existing submission controls.

![Idle capacity](diagrams/420.png)
