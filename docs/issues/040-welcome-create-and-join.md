# 040 — Welcome state with create and join dialogs

**Status:** Open · **Claimed by:** stream C · **Type:** Slice · **Journey:** J02 · **Effort:** 3.5 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

A computer that is not in a factory shows the welcome state of the factory page, where the user creates a factory or joins one with a code and lands on the board.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-035](../specs/L2.md#l2-035-factory-onboarding-page) — Factory onboarding page (AC1-AC3, adapted to the single factory page)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/welcome/README.md`
- Mocks: `docs/mocks/pages/factory (welcome state)`
- Mocks: `docs/mocks/dialogs/create-factory`
- Mocks: `docs/mocks/dialogs/join-factory`

## Depends on

- [038 — Create a factory and keep its secret safe](038-create-factory.md)
- [039 — Join codes and joining a factory](039-join-codes-and-joining.md)
- [023 — Job board](023-job-board.md)

## Scope

- Welcome state, nearby factories found on the network by name only.
- Create and join dialogs in default, invalid, busy and failed states; "Joined <name>" toast.
- Update L2-035 to the single-page design (mocks open question 1).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-035 AC1-AC3 (AC1 restated as "the board is replaced by the welcome state").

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

- 2026-12-19: the UI is built ahead of the backend, to the Magic Patterns design (see `docs/detailed-designs/web-ui/welcome-page/`). It calls the endpoints from the spec and shows the failed state while they answer 404. This slice completes when its backend dependencies land and the 404 fallback is removed.
