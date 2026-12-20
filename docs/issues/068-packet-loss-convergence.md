# 068 — Convergence under packet loss

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 2.5 days

Epic: [064 — Network resilience](064-epic-network-resilience.md)

## Goal

Eight simulated nodes with 20 % loss reach identical state within 30 s of 100 submissions, and no job runs twice at once.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-045](../specs/L2.md#l2-045-packet-loss-tolerance) — Packet-loss tolerance (AC1)

## Design

- Detailed design to write: `docs/detailed-designs/resilience/packet-loss/README.md`

## Depends on

- [065 — Partition tolerance and claim conflicts](065-partition-tolerance.md)

## Scope

- Soak test in the simulated network (long category, sampled in `npm test`).
- Fix any convergence bug found, each in its own commit.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-045 AC1.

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

- Bug found by the soak and fixed in its own commit: with one `JobClaimIntent` multicast, 20 % loss let two nodes each win the claim window (31 runs for 25 jobs). `LedgerReplicator` now sends claim events three times, 60 ms apart, inside the window.
- `PacketLossConvergenceTests`: 25 jobs in `npm test`, 100 with `TUTTI_LONG=1`, and `TUTTI_SEED` for other loss patterns. Seeds 1-5 and 68 converged in 14-19 s, with one run per job.
