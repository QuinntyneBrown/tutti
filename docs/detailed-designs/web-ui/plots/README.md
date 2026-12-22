# Live plots with legends and shared cursor

## Overview

`PlotView`, `PlotLegend` and `StackedPlotView` let users inspect historical and live numeric telemetry series over time. Series split into separate polylines across `null` gaps, display warning/danger limit lines, support pan/zoom/pause/reset via pointer and keyboard, and synchronize cursor position and time bounds across stacked panes.

## Description

- **`PlotLegend`** (`tutti-plot-legend`) — renders each series with swatch, name, readout value + unit (`—` when absent) and visibility toggle (`aria-pressed`).
- **`PlotView`** (`tutti-plot-view`) — responsive SVG canvas with grid, Y/X axes, limits, gap-aware segmented polylines, optional markers, cursor crosshair, pause snapshot, pan/zoom/reset controls and keyboard shortcuts (`ArrowLeft`, `ArrowRight`, `+`, `-`, `0`, `Space`).
- **`StackedPlotView`** (`tutti-stacked-plot-view`) — stacks multiple `PlotView` panes bound to shared `cursorTime` and `viewBounds` signals.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| [`L2-224`](../../../specs/L2.md#l2-224-live-plots-with-legends-and-shared-cursor) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | Provide single, overlaid and stacked live plots with legends, grids, limits, gaps, pan, zoom, pause, reset and synchronized stacked cursor. |

## Diagrams

![Stacked plots synchronization](diagrams/plots.png)
