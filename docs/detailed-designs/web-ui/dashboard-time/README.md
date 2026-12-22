# Dashboard time

## Overview

A dashboard supplies one time source to three independent views. The host decides which data to query for a committed interval. No network access or storage is required.

## Description

TimeSource reads epoch milliseconds synchronously and registers a tick callback. Angular effects release the old registration before replacing a source and on destruction. A fixed draft disconnects only the conductor. Parse UTC input by round-tripping ISO text to reject rollover dates. Keep the draft separate until both values are valid and strictly ordered.

ClockView uses local or UTC hours and displays noon and midnight as 12 in twelve-hour mode. TimerView stores accumulated milliseconds and the latest start instant. Sample now on each command so intervals between ticks count. Subtract elapsed time from a supplied duration and retain the sign past zero. The host supplies a continuous time base. Render status politely and ticks silently.

## Requirements

[L2-220](../../../specs/L2.md#l2-220-dashboard-time) · [Responsive layouts](../../../specs/L2.md#l2-055-responsive-layouts) · [Accessibility](../../../specs/L2.md#l2-056-accessibility) · [Pattern](../../../design-system/patterns/dashboard-time.html)

## Diagrams

![Angular components](diagrams/components.png)
![Time transitions](diagrams/time.png)
