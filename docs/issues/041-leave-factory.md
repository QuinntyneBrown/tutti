# 041 — Leave a factory

**Status:** Open · **Claimed by:** stream A · **Type:** Slice · **Journey:** J04 · **Effort:** 3 days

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

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
