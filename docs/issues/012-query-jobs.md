# 012 — Query jobs and job history

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 2.5 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

The UI can list jobs by status with cursor paging, read one job, and read a job's full event history.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-033 — Job board (AC3 API part: cursor paging)
- L2-050 — Structured logs and job audit (AC2)

## Design

- Detailed design to write: `docs/detailed-designs/jobs/query-jobs/README.md`

## Depends on

- [010 — Ledger events and deterministic job state](010-ledger-events-and-job-state.md)

## Scope

- `GET /api/jobs?status=&kind=&q=&limit=&cursor=`, `GET /api/jobs/{id}`, `GET /api/jobs/{id}/events`.
- Stable cursor paging, newest first for Done; `404` for unknown IDs.

## Out of scope

- Latency targets at 10,000 jobs (slice 078).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Paging returns 50 newest Done jobs, then the next page from the cursor.
- L2-050 AC2: events in deterministic order.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
