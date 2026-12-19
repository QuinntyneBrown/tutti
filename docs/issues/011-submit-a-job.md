# 011 — Submit a job through the API

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 3 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

`POST /api/jobs` validates a job draft, writes `JobCreated` durably and answers `202` with the job ID within 200 ms.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submit a job (AC2-AC4; AC1 propagation lands with slice 044)
- [L2-018](../specs/L2.md#l2-018-local-durable-storage) — Local durable storage (AC1)

## Design

- [Detailed design](../detailed-designs/jobs/submit-job/README.md)

## Depends on

- [007 — Protect the local API](007-protect-local-api.md)
- [010 — Ledger events and deterministic job state](010-ledger-events-and-job-state.md)

## Scope

- Draft validation with problem details for every invalid field; unknown properties rejected.
- 128 KiB request limit answered with `413` before the body is read.
- Repository URL scheme rule (`https`, `ssh`, `git@` only).
- Event fsynced before the response.

## Out of scope

- Deduplication (slice 013).
- Dependencies (slice 059).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-020 AC1 (local part: `202`, body, `Location`, timing).
- L2-020 AC2-AC4.
- L2-018 AC1: kill after `202`, restart, job exists.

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

- The draft is validated by walking the JSON by hand (`JobDraftParser`) so every invalid field is reported at once; the same rules serve peer input (L2-046).
- L2-018 AC1 is tested by stopping the node right after `202` and reopening its data folder; the write is committed with `synchronous = FULL` before the response.
