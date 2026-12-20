# 118 — Epic: The tutti command

**Status:** Completed · **Type:** Epic · **Journey:** J22 · **Effort:** 8 days

Parent epic: [093 — Epic: Client programs run jobs on Tutti](093-epic-client-programs.md)

## Goal

A person submits, follows, waits for and cancels jobs from a terminal with `tutti`. It reads the client token from `TUTTI_TOKEN` and accepts a certificate file.

Journeys served: J22.

## Builds on

Starts when [094](094-epic-client-tokens.md) and [100](100-epic-client-jobs-api.md) are Completed. Runs in parallel with [107](107-epic-live-updates.md) and [113](113-epic-home-network.md), and needs nothing from them: [123 — tutti follow](123-tutti-follow.md) reads the output stream that the job's page already uses ([026](026-job-detail-drawer.md), [063](063-remote-output-stream.md)), not the new event stream of 107.

## Slices

Tick a slice when its issue is Completed. Each slice ships on its own and can be tested by a person; work them in this order unless their dependencies allow otherwise.

- [x] [119 — tutti submit and tutti jobs](119-tutti-submit-and-jobs.md) — 3 days
- [x] [120 — tutti wait prints the job's output](120-tutti-wait.md) — 1.5 days
- [x] [121 — tutti cancel](121-tutti-cancel.md) — 0.5 day
- [x] [122 — The tutti certificate file option](122-tutti-cacert-option.md) — 1 day
- [x] [123 — tutti follow](123-tutti-follow.md) — 2 days

## Requirements

[L2-079](../specs/L2.md#l2-079-tutti-submit-and-tutti-jobs), [L2-080](../specs/L2.md#l2-080-tutti-wait), [L2-081](../specs/L2.md#l2-081-tutti-cancel), [L2-082](../specs/L2.md#l2-082-tutti-certificate-option), [L2-083](../specs/L2.md#l2-083-tutti-follow).

## Done when

Every slice above is Completed, its requirements are Implemented in [L2](../specs/L2.md), and the journeys it serves are updated in [journeys.md](../journeys.md).
