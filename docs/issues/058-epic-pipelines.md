# 058 — Epic: Pipelines

**Status:** Completed · **Type:** Epic · **Journey:** J12 · **Effort:** 9 days

## Goal

Jobs depend on other jobs, so a spec → design → implement → test → review pipeline runs in order unattended, and each stage sees its predecessors' results. Stages can wait on jobs and whole workflows.

Journeys served: J12.

## Slices

Tick a slice when its issue is Completed. Each slice is no more than 4 days.

- [x] [059 — Job dependencies](059-job-dependencies.md) — 3.5 days
- [x] [060 — Dependency results downstream and the dependency picker](060-pipeline-context-and-picker.md) — 2.5 days

- [x] [403 — Chain jobs and workflows](403-chain-jobs-and-workflows.md) — 3 days

## Done when

Every slice above is Completed, and the journeys it serves are updated in [journeys.md](../journeys.md).
