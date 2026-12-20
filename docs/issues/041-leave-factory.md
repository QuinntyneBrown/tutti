# 041 — Leave a factory

**Status:** Completed · **Type:** Slice · **Journey:** J04 · **Effort:** 3 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

A node leaves its factory after confirming, hands back or cancels its running jobs, tells its peers, and forgets the secret and ledger.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-006](../specs/L2.md#l2-006-leave-a-factory) — Leave a factory (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/factory/leave-factory/README.md`
- Mocks: `docs/mocks/dialogs/leave-factory`

## Depends on

- [039 — Join codes and joining a factory](039-join-codes-and-joining.md)
- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)

## Scope

- `POST /api/factory/leave` with `runningJobs: requeue | cancel`.
- Leave dialog with the running-job count in default, busy and failed states.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-006 AC1-AC3.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- `POST /api/factory/leave` (`runningJobs`: `requeue` by default, or `cancel`), `LeaveService`, `JobWorker.Hold` and `StopAllAsync` (each run has its own cancellation), `LedgerReplicator.FlushAsync`, `LedgerStore.ClearAll` with the `ledger_origin_floor` table so a node that rejoins continues its sequence.
- Steps 3-5: the leave dialog, its mocks (`docs/mocks/dialogs/leave-factory`: default, busy, failed) and the Magic Patterns `LeaveFactoryDialog` already existed from the settings drawer work; no design change. The dialog sends `{ runningJobs: "requeue" }`.
- Peers get the requeue by multicast before the node leaves. If that datagram is lost, nothing repairs it from the leaving node; the peers' lease expiry for jobs on vanished nodes (056) covers that case.
