# 074 — Windows per-user logon task

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 3 days

Epic: [070 — Node service and installation](070-epic-node-service.md)

## Goal

The node starts at sign-in in the user's session on Windows, restarts after a crash and shows a tray icon with its URL.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-031](../specs/L2.md#l2-031-run-in-the-users-session) — Run in the user's session (AC3)
- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle (AC1)

## Design

- Detailed design to write: `docs/detailed-designs/service/windows/README.md`

## Depends on

- [071 — Service lifecycle: single instance and graceful stop](071-service-lifecycle.md)

## Scope

- Scheduled task at logon with restart on failure; tray icon; PowerShell install and uninstall.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Task XML tests; manual check recorded.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: the tray menu is a native Windows notification-area menu drawn by the OS, with no web UI; it uses the Tutti logo icon. The menu labels are listed in the detailed design
- [x] 4. HTML mocks match the design (UI) — N/A: native OS menu, see step 3
- [x] 5. Design system updated (UI) — N/A: native OS menu, see step 3
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Taken by stream A, which had finished its own slices; it was unclaimed and ready.
- Task Scheduler's shortest restart interval is one minute, so the tray (`backend/src/Tutti.Tray`) supervises the node. Its logic, `NodeSupervisor` and `NodeAddress` in `backend/src/Tutti.Service`, is unit-tested in `NodeSupervisorTests`. The node runs its graceful stop when the named event in `Tutti:Service:StopEvent` is set (`StopEventListener`, `StopEventTests`).
- Task XML and install/uninstall: `tests/windows-logon-task.test.mjs`. It runs the PowerShell with the ScheduledTasks cmdlets stubbed, and is skipped where `pwsh` is not installed.
- Tests written first: the installer tests failed 6 of 6, the supervisor tests did not compile (no `Tutti.Service`), and the stop-event test timed out.

## Manual check (done 2026-12-19)

On Windows 11 (arm64), with the node and tray published from this checkout for `win-arm64`:

1. `install.ps1 -App <folder>` printed "Tutti is running at http://localhost:7700". The task was `Running`, with a principal of `Interactive` and `Limited`.
2. `Stop-Process -Force` on `Tutti.Node`: the tray started it again in 2.2 s, and `/api/health` answered 200 at 2.5 s. `tray.log` recorded "Tutti.Node exited with code -1; starting it again in 2 s".
3. `install.ps1 -Uninstall` quit through the tray's quit event in about 1 s, with no kill and no restart. The task and both processes were gone. The test data was then deleted.

Not checked:
- The icon and menu were not inspected on screen.
- No sign-out and sign-in was done to see the logon trigger fire. `Start-ScheduledTask` ran the same task.
- L2-031 AC3 (`git ls-remote` against a private repository).
