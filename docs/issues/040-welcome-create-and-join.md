# 040 — Welcome state with create and join dialogs

**Status:** Completed · **Type:** Slice · **Journey:** J02 · **Effort:** 3.5 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

A computer that is not in a factory shows the welcome state of the factory page, where the user creates a factory or joins one with a code and lands on the board.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-035](../specs/L2.md#l2-035-factory-onboarding-page) — Factory onboarding page (AC1-AC3, adapted to the single factory page)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/welcome-page/README.md`](../detailed-designs/web-ui/welcome-page/README.md)
- Magic Patterns: Tutti App design, Welcome screen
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

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

- 2026-12-19: the UI is built ahead of the backend, to the Magic Patterns design (see `docs/detailed-designs/web-ui/welcome-page/`). It calls the endpoints from the spec and shows the failed state while they answer 404. This slice completes when its backend dependencies land and the 404 fallback is removed.
- 2026-12-19: completed. The dialogs now run against `POST /api/factory` (038) and `POST /api/factory/join` (039); the `MEMBERSHIP_404_MEANS_NONE` fallback is gone, so a `404` from `GET /api/factory` always sends the factory routes to `/welcome` (L2-035 AC1), and a node that doesn't answer keeps the factory page with its "Tutti isn't running" state. The "this version can't create/join factories" failures were removed; a `409` on join says to leave the current factory first. The top bar and the Computers panel name the factory. Acceptance tests: `welcome-page.spec.ts` (AC1 redirect, AC2 join and toast, AC3 invalid code with focus, create, 409, 429); the test harness now answers `GET /api/factory` with Studio unless a test asks for "in no factory".
- L2-035 AC4 is not done: a computer in no factory cannot read announcements encrypted with another factory's key, and no node lists nearby factories. The list shows its empty state; L2-035 says so.
- Magic Patterns Welcome screen, the mocks in `docs/mocks/pages/welcome` and `docs/mocks/dialogs/create-factory` / `join-factory`, and the design system (`welcome` layout) were already aligned when the UI was built ahead; no design change here.
