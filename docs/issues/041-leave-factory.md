# 041 — Leave a factory

**Status:** Open · **Type:** Slice · **Journey:** J04 · **Effort:** 3 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

A node leaves its factory after confirming, hands back or cancels its running jobs, tells its peers, and forgets the secret and ledger.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-003 — Leave a factory (AC1-AC3)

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

- L2-003 AC1-AC3.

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
