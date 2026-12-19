# 012 — Query jobs and job history

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 2.5 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

The UI can list jobs by status with cursor paging, read one job, and read a job's full event history.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list (AC3 API part: cursor paging)
- [L2-053](../specs/L2.md#l2-053-structured-logs-and-job-audit) — Structured logs and job audit (AC2)

## Design

- [Detailed design](../detailed-designs/jobs/query-jobs/README.md)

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
- L2-053 AC2: events in deterministic order.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Text search (`q`) matches the title only; prompts are left out of lists so the board never ships large prompts.
