# Schedule and stop a workflow loop

## Overview

A loop is a job card with a repeat interval. The owner can repeat its prompt, the prompt and all jobs that follow it, or the entire workflow. One schedule belongs to the first run. Each later run creates fresh jobs. The browser can close after starting the loop.

## Description

**Editor.** WorkflowCanvas offers the Loop tool by pointer, drag or keyboard and marks a loop with a clock. WorkflowPage allows one loop. The inspector preserves the owner’s wording and offers a repeat scope. JobMetadataGenerator asks the on-device Prompt API for a whole number of seconds. Fixed English durations have a local parser. It handles common units and phrases such as every half hour. Calendar times need a different scheduler and are refused. A delay between edits limits requests. A version check discards superseded results. The page displays the resolved value and source before accepting a save or run. An empty or uncertain interval stays invalid.

**Validation and storage.** WorkflowDefinition.Plan checks the prompt and requires a nonempty interval of at most 160 characters, 60 to 31,536,000 whole seconds and a known scope. Templates store the original text and duration. Only WorkflowService.Start creates a schedule. Its first transaction writes the entire graph, jobs and a row in `workflow_loops` keyed by the original run ID. Each participating run stores its loop ID. A retried request reads the same run and schedule.

**Execution.** WorkflowScheduler uses the node’s TimeProvider while storage and membership are available. WorkflowSchedules reads due rows by time. WorkflowService serializes ticks, starts and stops. It checks the last run and advances past missed intervals in one step from the previous deadline. If any job is still queued, blocked or running, the tick is skipped. Otherwise the service builds a fresh graph using the original scope. Branch selection follows outgoing links from the loop. Dependencies inside the selection refer to new jobs. Dependencies outside it refer to the original jobs so their results and failure rules still apply. The new run shows the selected cards and their internal links. Use as draft opens the full original graph. LedgerStore commits the next deadline, last run ID, run graph and job events together. A failure rolls back all four.

**Control.** WorkflowEndpoints lists active loops under `/api/workflows/loops` and accepts an owner POST at `/api/workflows/loops/{id}/stop`. WorkflowLoopStatus shows a localized next time and the stop button on the list and the run. Active schedules refresh even when the latest jobs have finished. A stopped record remains visible in the run history. Stopping prevents new dispatches and leaves previously queued work unchanged. Leaving the factory clears the schedules with the runs.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-092](../../../specs/L2.md#l2-092-workflow-loops) | [L1-026](../../../specs/L1.md#l1-026-workflows) | The owner shall be able to add one loop with a prompt and a plain-language interval to a workflow, see what will repeat and stop future runs. |

## Diagrams

The owner chooses what a loop repeats.

![Context](diagrams/c4-context.png)

The node keeps time while the browser is closed.

![Containers](diagrams/c4-container.png)

The scheduler delegates dispatch to the same service as the editor.

![Components](diagrams/c4-component.png)

The schedule refers to the most recent run. Each run points back to its schedule.

![Structure](diagrams/class.png)

Every change invalidates the previous interpretation until the editor receives a current result.

![Resolve](diagrams/sequence-resolve.png)

The first run and its schedule have one commit point.

![Start](diagrams/sequence-start.png)

The timer advances the deadline even if the prior execution is still busy.

![Tick](diagrams/sequence-tick.png)

The stop action and a due tick take the same lock.

![Stop](diagrams/sequence-stop.png)
