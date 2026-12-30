# 414 — Factory Gantt and capacity planning

**Status:** Completed · **Type:** Epic · **Journey:** J09 · **Effort:** 14 days

## Goal

Find when the factory will run out of work and plan enough jobs to fill days of available slots.

## Requirements

- [L2-326](../specs/L2.md#l2-326-factory-gantt-history) — Historical execution

## Design

- [Historical Gantt](../detailed-designs/web-ui/gantt/README.md)

## Slices

- [x] [415 — Inspect job history in a full-screen Gantt chart](415-gantt-history.md)
- [x] [416 — Measure historical slot utilization](416-gantt-capacity.md)
- [x] [417 — Estimate execution times](417-gantt-estimates.md)
- [x] [418 — Forecast the job queue](418-gantt-queue.md)
- [x] [419 — Project scheduled and nested workflows](419-gantt-workflows.md)
- [x] [420 — Find and fill idle capacity](420-gantt-gaps.md)
