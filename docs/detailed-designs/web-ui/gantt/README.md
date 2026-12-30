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
