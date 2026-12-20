# 030 — Replay protection and hybrid logical clock

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

Replayed or badly skewed datagrams are rejected, sequence numbers survive restarts, and event timestamps follow causal order across clocks that differ by up to 60 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-012](../specs/L2.md#l2-012-replay-protection) — Replay protection (AC1-AC3)
- [L2-016](../specs/L2.md#l2-016-ledger-events-and-deterministic-job-state) — Ledger events and deterministic job state (AC3)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/replay-protection/README.md`

## Depends on

- [029 — Message envelope and AEAD encryption](029-message-envelope-and-encryption.md)

## Scope

- Per-sender 1024-entry sliding window.
- Persisted sequence high-water mark with a reserved block per restart.
- HLC used for envelope and ledger timestamps; clock-skew flag per peer.

## Out of scope

- Clock-skew banner UI (slice 067).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-012 AC1-AC3 (AC3 API part).
- L2-016 AC3.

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

- Replay and skew checks run after authentication, so forged datagrams cannot move a window or flag a peer.
- The clock-skew flag is `ReplayGuard.SkewedPeers`; `GET /api/peers` reports it from 032.
- Envelope sequence numbers (`SequenceCounter`, table `mesh_sequence`) are separate from ledger event sequences.
