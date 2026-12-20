# 046 — Supersede concurrent duplicate jobs

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
