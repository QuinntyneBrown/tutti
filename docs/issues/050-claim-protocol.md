# 050 — Claim protocol

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 4 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Queued jobs are spread across eligible nodes by priority and age, and each job is run by exactly one node.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-023](../specs/L2.md#l2-023-claim-protocol) — Claim protocol (AC1-AC3)
- [L2-024](../specs/L2.md#l2-024-node-accepting-controls) — Node accepting controls (AC2-AC3)

## Design

- [Claim protocol](../detailed-designs/scheduling/claim-protocol/README.md)

## Depends on

- [049 — Capability matching and eligibility](049-capability-matching.md)
- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)
- [034 — Reliable directed messages](034-reliable-directed-messages.md)
- [044 — Replicate ledger events over the mesh](044-replicate-ledger-events.md) — added 2026-12-19: every eligible node must see the queued job and the other nodes' `JobClaimIntent`s, which needs replicated ledger events

## Scope

- `JobClaimIntent`, 300 ms claim window, deterministic winner, `ClaimCommit` over reliable messages.
- Replace the single-node worker's local claim with the protocol; isolated mode keeps working.

## Out of scope

- Partition conflicts (slice 065).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-023 AC1-AC3; L2-024 AC2-AC3 in the simulated network.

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

- `JobClaimed` is the commit, replicated as a ledger event; a separate `ClaimCommit` over reliable messages was not needed (see the detailed design).
- Tests: `backend/tests/Tutti.Acceptance/ClaimProtocolTests.cs`. Multi-node tests that wait for a run now move the fake clock (`TestNode.Eventually(condition, time)`), because the claim window runs on node time.
