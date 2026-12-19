# 009 — Epic: Jobs on a single node

**Status:** Completed · **Type:** Epic · **Journey:** J08 · **Effort:** 26 days

## Goal

One computer on its own can queue a job, deduplicate it, run its agent CLI in an isolated workspace and record the result. This is the core job model before any networking, and it is what a node does in `isolated` mode.

Journeys served: J07, J09, J05, J08.

## Slices

Tick a slice when its issue is Completed. Each slice is no more than 4 days.

- [x] [010 — Ledger events and deterministic job state](010-ledger-events-and-job-state.md) — 4 days
- [x] [011 — Submit a job through the API](011-submit-a-job.md) — 3 days
- [x] [012 — Query jobs and job history](012-query-jobs.md) — 2.5 days
- [x] [013 — Deduplicate active jobs on one node](013-deduplicate-active-jobs.md) — 2 days
- [x] [014 — Agent profiles and CLI probe](014-agent-profiles-and-probe.md) — 3 days
- [x] [015 — Isolated job workspace and repository checkout](015-isolated-job-workspace.md) — 3 days
- [x] [016 — Run the agent with a local worker](016-local-worker-runs-agent.md) — 4 days
- [x] [017 — Redact credentials from output and logs](017-redact-credentials.md) — 2.5 days
- [x] [018 — Push the job branch](018-push-job-branch.md) — 2 days

## Done when

Every slice above is Completed, and the journeys it serves are updated in [journeys.md](../journeys.md).
