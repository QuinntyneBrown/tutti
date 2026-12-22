# Configurable dial and meter gauges

## Overview

`GaugeView` renders a numeric telemetry reading as a filled dial, needle dial, vertical meter or inverted meter against configured bounds and warning/critical limits, while delegating horizontal percentage bars to Tutti's unchanged `Meter`. `GaugeOptionsInspector` lets users configure form, bound mode and numeric thresholds.

## Description

- **`GaugeView`** (`tutti-gauge-view`) — handles zero (`0`), out-of-range (clamps geometry while preserving exact numeric text and "Out of range" label), invalid (`null`/`NaN` -> `—`, "No reading") and stale ("Stale"). Delegates `meter-horizontal` to unchanged `Meter` (horizontal custom scale/thresholds intentionally omitted per epic 212).
- **`GaugeOptionsInspector`** (`tutti-gauge-options-inspector`) — composes `Select`, `FormField`, `NumberField` to edit `form`, `boundMode`, `min`, `max`, `warningLow`, `warningHigh`, `dangerLow`, `dangerHigh` and `precision`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| [`L2-226`](../../../specs/L2.md#l2-226-configurable-dial-and-meter-gauges) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | Implement filled/needle dials, vertical/inverted meters and options inspector while keeping Meter unchanged. |

## Diagrams

![Gauge configuration flow](diagrams/gauges.png)
