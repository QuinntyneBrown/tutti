# 050 — Claim protocol

**Status:** Open · **Type:** Slice · **Journey:** J08 · **Effort:** 4 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Queued jobs are spread across eligible nodes by priority and age, and each job is run by exactly one node.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-020 — Claim protocol (AC1-AC3)
- L2-021 — Node accepting controls (AC2-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/scheduling/claim-protocol/README.md`

## Depends on

- [049 — Capability matching and eligibility](049-capability-matching.md)
- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)
- [034 — Reliable directed messages](034-reliable-directed-messages.md)

## Scope

- `JobClaimIntent`, 300 ms claim window, deterministic winner, `ClaimCommit` over reliable messages.
- Replace the single-node worker's local claim with the protocol; isolated mode keeps working.

## Out of scope

- Partition conflicts (slice 065).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-020 AC1-AC3; L2-021 AC2-AC3 in the simulated network.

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
