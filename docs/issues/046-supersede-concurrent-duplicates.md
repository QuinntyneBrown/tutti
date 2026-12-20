# 046 — Supersede concurrent duplicate jobs

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

When two nodes accept the same draft at once, the later job is marked superseded with a reference to the first, and only one runs.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-021](../specs/L2.md#l2-021-deduplicate-active-jobs) — Deduplicate active jobs (AC3)

## Design

- Detailed design to write: `docs/detailed-designs/jobs/deduplication/README.md`

## Depends on

- [044 — Replicate ledger events over the mesh](044-replicate-ledger-events.md)
- [013 — Deduplicate active jobs on one node](013-deduplicate-active-jobs.md)

## Scope

- Deterministic `JobSuperseded` derivation in the reducer.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-021 AC3.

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

- Superseding is derived, not recorded: `LedgerStore.Project` cancels a `Blocked` or `Queued` job when an earlier job with the same identity (smaller created HLC, then job ID) was created at most 2 s before it, is not itself superseded, and had not finished before it. Each identity whose job is new or changes status or `supersededBy` gets one ordered pass per batch (index `ix_jobs_dedup_created`), so the result does not depend on arrival order and 2500 identical drafts still replicate quickly. `RebuildReadModel` projects twice for the same reason.
- A job already `Running` is never superseded.
