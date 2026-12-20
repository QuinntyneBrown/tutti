# 094 — Epic: Client tokens

**Status:** Completed · **Type:** Epic · **Journey:** J18 · **Effort:** 13.5 days

Parent epic: [093 — Epic: Client programs run jobs on Tutti](093-epic-client-programs.md)

## Goal

The owner creates, names, renames and revokes client tokens under **Clients & network**, a new Settings page. A client program signs in with its token, submits jobs through the existing jobs endpoint and sees only the jobs it sent. Every job records the client that sent it, and the Jobs page and the job's own page show it. This works on this computer, at `http://localhost:7700` and `https://tutti.local`; the home network comes with [113](113-epic-home-network.md).

Journeys served: J18, J19.

## Builds on

Only completed epics, so it can start now: [019](019-epic-factory-page.md) (Settings drawer, Jobs page and job detail), [009](009-epic-single-node-jobs.md) (jobs API and redaction) and [043](043-epic-distributed-scheduling.md) (replication).

## Slices

Tick a slice when its issue is Completed. Each slice ships on its own and can be tested by a person; work them in this order unless their dependencies allow otherwise.

- [x] [095 — Create and name client tokens in Settings](095-create-client-tokens.md) — 3.5 days
- [x] [096 — Sign in with a client token](096-sign-in-with-a-client-token.md) — 2 days
- [x] [097 — Rename and revoke client tokens](097-rename-and-revoke-client-tokens.md) — 2 days
- [x] [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md) — 3 days
- [x] [099 — The Jobs page and the job's page show each job's client](099-jobs-page-shows-client.md) — 3 days

## Requirements

[L2-059](../specs/L2.md#l2-059-create-and-name-client-tokens), [L2-060](../specs/L2.md#l2-060-sign-in-with-a-client-token), [L2-061](../specs/L2.md#l2-061-rename-and-revoke-client-tokens), [L2-062](../specs/L2.md#l2-062-clients-submit-jobs-and-see-only-their-own), [L2-063](../specs/L2.md#l2-063-show-which-client-sent-each-job).

## Done when

Every slice above is Completed, its requirements are Implemented in [L2](../specs/L2.md), and the journeys it serves are updated in [journeys.md](../journeys.md).
