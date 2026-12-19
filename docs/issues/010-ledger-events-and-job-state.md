# 010 — Ledger events and deterministic job state

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 4 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

Job state is computed from an append-only set of ledger events, and the same events in any order give the same state.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-016](../specs/L2.md#l2-016-ledger-events-and-deterministic-job-state) — Ledger events and deterministic job state (AC1-AC2; AC3 (HLC) lands with slice 030)

## Design

- [Detailed design](../detailed-designs/ledger/job-state/README.md)

## Depends on

- [006 — Local durable storage and node identity](006-local-storage-and-identity.md)
- [008 — Test seams and the simulated network](008-test-seams-and-simulated-network.md)

## Scope

- Event types `JobCreated` to `JobSuperseded`, with origin node ID, per-origin sequence and timestamp.
- Pure reducer from events to job state with a total order on events and terminal-state rules.
- SQLite event store with an index by job; job read model rebuilt from events.
- Property-based test (FsCheck or equivalent) with at least 1000 random orderings.

## Out of scope

- Mesh replication (slice 044).
- Compaction (slice 069).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-016 AC1 property test.
- L2-016 AC2: a terminal job stays terminal and keeps the late event for audit.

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

- The property test uses seeded random histories and shuffles (50 histories × 20 orderings, plus one history × 1000 orderings with duplicates) instead of adding FsCheck.
- `AttemptCount` counts attempts used up (failed completions and requeues that consume an attempt); the running attempt is `AttemptCount + 1`. This reconciles L2-025 AC1, L2-026 AC1 and L2-006 AC2.
