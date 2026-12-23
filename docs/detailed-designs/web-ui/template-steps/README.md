# Choose template jobs

## Overview

Owners can disable steps for one launch without changing a saved workflow.

## Description

WorkflowPage keeps skipped IDs outside the draft. Walk backward through skipped predecessors with a visited set per retained card. Stop at retained IDs and deduplicate them. Use the projected graph for readiness, validation, parameter prompts, metadata and launch. Keep the full graph for save and export. Selection changes invalidate pending submissions. Reject an empty launch.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-254 | L1-026 | Owners can disable steps for one launch without changing a saved workflow. |

## Diagrams

The owner controls the launch in Tutti.

![context](diagrams/context.png)

The editor submits to the local node.

![container](diagrams/container.png)

The editor builds a request for the node.

![component](diagrams/component.png)

The editor owns transient input.

![classes](diagrams/classes.png)

Choose template jobs.

![launch](diagrams/launch.png)
