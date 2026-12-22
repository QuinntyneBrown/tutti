# Bar, scatter and series displays

## Overview

`BarGraphView` compares categorical quantities, `ScatterPlotView` plots paired X/Y measurements, and `PlotSeriesInspector` lets operators configure series colours, markers, lines, interpolation, axis assignment, grid, limits and legend visibility with one-click restoration to the host baseline configuration.

## Description

- **`BarGraphView`** (`tutti-bar-graph-view`) — SVG bars with X/Y labels, grid lines, explicit values and distinct handling for missing/NaN entries (never coerced to 0).
- **`ScatterPlotView`** (`tutti-scatter-plot-view`) — SVG X/Y scatter plot with axis titles, series legend and explicit reporting of skipped invalid/missing coordinates.
- **`PlotSeriesInspector`** (`tutti-plot-series-inspector`) — composes `SwatchPicker`, `Checkbox`, `Select` and `Button` to edit `PlotDisplayConfig` immutably and restore `baseline` on demand.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| [`L2-225`](../../../specs/L2.md#l2-225-bar-scatter-and-plot-series-configuration) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | Render bar and scatter charts with labelled axes, edit series and display options via inspector, restore host configuration, and distinguish missing/invalid samples. |

## Diagrams

![Charts and series inspector](diagrams/charts.png)
