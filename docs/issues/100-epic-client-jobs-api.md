# 100 — Epic: Client jobs API

**Status:** Completed · **Type:** Epic · **Journey:** J19 · **Effort:** 13 days

Parent epic: [093 — Epic: Client programs run jobs on Tutti](093-epic-client-programs.md)

## Goal

A client's job carries a prompt, an output format and a time limit, and can ask for JSON output that matches a schema, which Tutti checks before the job finishes. The client reads the job's output and cancels its jobs. Sending the same job twice with one key makes one job, and Tutti says plainly when no computer can take a job.

Journeys served: J19.

## Builds on

Starts when [094](094-epic-client-tokens.md) is Completed.

## Slices

Tick a slice when its issue is Completed. Each slice ships on its own and can be tested by a person; work them in this order unless their dependencies allow otherwise.

- [x] [101 — Give a job a time limit](101-job-time-limit.md) — 1.5 days
- [x] [102 — Choose a job's output format and read its output](102-output-format-and-read-output.md) — 3 days
- [x] [103 — Check JSON output against a schema before finishing](103-json-output-schema.md) — 2.5 days
- [x] [104 — Clients cancel their own jobs](104-clients-cancel-own-jobs.md) — 1 day
- [x] [105 — One idempotency key, one job](105-one-key-one-job.md) — 2.5 days
- [x] [106 — Say plainly when no computer can take a job](106-no-computer-can-take-job.md) — 2.5 days

## Requirements

[L2-064](../specs/L2.md#l2-064-job-time-limit), [L2-065](../specs/L2.md#l2-065-output-format-and-job-output), [L2-066](../specs/L2.md#l2-066-json-output-that-matches-a-schema), [L2-067](../specs/L2.md#l2-067-clients-cancel-their-own-jobs), [L2-068](../specs/L2.md#l2-068-one-idempotency-key-one-job), [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job).

## Done when

Every slice above is Completed, its requirements are Implemented in [L2](../specs/L2.md), and the journeys it serves are updated in [journeys.md](../journeys.md).
