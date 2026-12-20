# 044 — Replicate ledger events over the mesh

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Each new ledger event is written locally and then multicast, so a job created on one node is visible on every online peer within 1 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-020](../specs/L2.md#l2-020-submit-a-job) — Submit a job (AC1 propagation)
- [L2-033](../specs/L2.md#l2-033-real-time-event-stream) — Real-time event stream (AC1 for peer changes)

## Design

- [Replicate ledger events](../detailed-designs/ledger/replication/README.md)

## Depends on

- [032 — Presence announcements and peer liveness](032-presence-and-liveness.md)
- [035 — Chunked payload transfer](035-chunked-transfers.md)
- [011 — Submit a job through the API](011-submit-a-job.md)

## Scope

- Event multicast (chunked when large), validation on receipt, idempotent apply.
- SSE scopes raised for remote events.

## Out of scope

- Repair of lost events (slice 045).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-020 AC1 across 3 simulated nodes; L2-033 AC1 for a peer-created job.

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

- Until the claim protocol ([050](050-claim-protocol.md)), `JobWorker` claims only jobs this node created, so a replicated job is not run by every accepting peer. 050 lifts this.
- Acceptance tests: `LedgerReplicationTests` (three simulated nodes); codec: `LedgerBatchCodecTests`.
