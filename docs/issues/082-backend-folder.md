# 082 — Move the .NET code into a backend folder

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 0.5 days

## Goal

All .NET code lives under `backend/`, off the repository root, next to `frontend/`: projects in `backend/src`, test projects in `backend/tests`, and the solution at `backend/Tutti.slnx`.

## Requirements

- None changed: the node's behaviour is the same.

## Design

- [Solution layout](../detailed-designs/node-host/solution-layout/README.md)
- [ADR-0001](../adr/general/0001-node-stack-and-repository-layout.md), amended for the new layout

## Depends on

- [081 — Frontend Angular workspace](081-frontend-angular-workspace.md)

## Scope

- `git mv` `src/Tutti.Node` to `backend/src/`, the `Tutti.Acceptance`, `Tutti.Node.Tests` and `Tutti.Testing` projects to `backend/tests/`, and `Tutti.slnx` and `global.json` to `backend/`. The relative project references are unchanged.
- `scripts/test.mjs` runs `dotnet test Tutti.slnx` from `backend/`, so `backend/global.json` applies.
- The Angular build output, `.gitignore`, the traceability test and the designs point at `backend/`.

## Out of scope

- The Node tooling tests (`tests/*.test.mjs`) stay in the root `tests/` folder: they test the issues viewer and scripts, not the backend.

## Acceptance tests

- The existing .NET unit and acceptance tests pass from the new location.
- `traceability.test.mjs` finds the acceptance tests under `backend/tests/Tutti.Acceptance`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — N/A: no behaviour changes.
- [x] 2. Journeys updated at start — N/A: repository layout only.
- [x] 3. Magic Patterns design confirmed (UI) — N/A: nothing visible changes.
- [x] 4. HTML mocks match the design (UI) — N/A: nothing visible changes.
- [x] 5. Design system updated (UI) — N/A: nothing visible changes.
- [x] 6. Detailed design written — solution layout and ADR updated.
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to the `major-fixes` branch

## Notes

- This work is on the long-lived `major-fixes` branch, not `main`, at the user's request.
