# 422 — Agent operations under unreliable connectivity

**Status:** Completed · **Type:** Epic · **Journey:** J15 · **Effort:** 6 days

## Goal

Help the owner’s agent keep approved work moving and check workers during network loss. Measure successful work per hour against a comparable baseline before claiming a tenfold improvement. Full slot occupancy is a target subject to eligible work and available computers.

## Requirements

- [L2-101](../specs/L2.md#l2-101-explain-why-a-computer-cannot-take-work)
- Depends on [Factory Gantt and capacity planning](414-factory-gantt.md).

## Design

Extend [factory recovery](../detailed-designs/observability/factory-recovery/README.md).

## Slices

- [x] [423 — Direct reachability checks](423-direct-reachability.md)
- [x] [424 — Agent planning and recovery](424-agent-planning.md)
