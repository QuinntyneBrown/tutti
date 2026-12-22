# Latest values and autoflow

## Overview

`LatestTable`, `LatestTableSet` and `AutoflowView` display the most recent reading per telemetry source within active time bounds. Out-of-order older samples never overwrite newer readings; changing time bounds re-evaluates the latest eligible sample per source; removing a source cleans up its row or tile immediately.

## Description

- **`reduceLatestEntries`** (`lib/latest-values/latest-values.ts`) — pure selector mapping `sources`, `samples` and optional `TimeBounds` to one `LatestEntry` per source with the highest-timestamp sample inside `[start, end]`.
- **`LatestTable`** (`tutti-latest-table`) — composes unchanged `Table` and `Badge` for a single source list.
- **`LatestTableSet`** (`tutti-latest-table-set`) — groups sources by `group` and renders a labelled `LatestTable` per group.
- **`AutoflowView`** (`tutti-autoflow-view`) — responsive auto-fill grid reflowing columns cleanly from 320 px to 2560 px.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| [`L2-223`](../../../specs/L2.md#l2-223-latest-value-tables-and-autoflow-view) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | Provide single and grouped latest-value tables and responsive autoflow view keeping only the newest in-bounds sample per source. |

## Diagrams

![Latest values data flow](diagrams/latest-values.png)
