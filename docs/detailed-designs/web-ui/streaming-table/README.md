# Streaming telemetry table

## Overview

`StreamingTable` lets operators inspect historical and live telemetry rows around Tutti's unchanged `Table`, `Menu`, `Checkbox` and `DescriptionList` primitives. Pausing freezes the visible snapshot while buffering newly arriving rows; resuming shows the accumulated rows without losing filters, column visibility or order, sort state, marked rows or keyboard focus.

## Description

- **`StreamingTable`** (`frontend/projects/components/src/lib/streaming-table/`) — takes `caption`, `columns: StreamingColumn[]`, `rows: StreamingRow[]`, optional `bounds: TimeBounds | null`, and models `paused`, `markedIds`, `selectedId`.
- **Pause buffering** — when `paused()` turns `true`, the component captures the current snapshot; subsequent host `rows()` updates increment `bufferedCount` without mutating the rendered rows until `paused` becomes `false`.
- **Column configuration** — toggles visibility per column and shifts columns left/right inside an inline configuration panel, keeping `Menu` and `Table` untouched.
- **Datum details** — selecting a row renders its full timestamp, source, state and column values using unchanged `DescriptionList` and `Fact`.
- **Skipped Cupola equivalents** — `column-menu` and `datum-detail-view` are composed from existing primitives rather than added as separate controls.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| [`L2-222`](../../../specs/L2.md#l2-222-streaming-telemetry-table) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | The shared component library shall provide a streaming telemetry table composed around unchanged `Table`, `Menu`, `Checkbox` and `DescriptionList` primitives with pause/resume buffering, filtering, sorting, row marking, column visibility/order and readable limit, stale and missing states. |

## Diagrams

The sequence below traces live updates, pausing/buffering and column configuration.

![Streaming table sequence](diagrams/streaming-table.png)
