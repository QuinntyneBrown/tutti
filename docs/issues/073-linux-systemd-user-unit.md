# 073 — Linux systemd user unit

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 2 days

Epic: [070 — Node service and installation](070-epic-node-service.md)

## Goal

`systemctl --user is-active tutti-node` prints `active`, and the node restarts after a crash.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-031](../specs/L2.md#l2-031-run-in-the-users-session) — Run in the user's session (AC2-AC3)
- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle (AC1)

## Design

- Detailed design to write: `docs/detailed-designs/service/linux/README.md`

## Depends on

- [071 — Service lifecycle: single instance and graceful stop](071-service-lifecycle.md)

## Scope

- Unit file with `Restart=always`, install and uninstall script.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Unit file tests; manual check recorded.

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

- Taken by stream A, which had finished its own slices; it was unclaimed and ready.
- `installer/linux/install.sh` (publish, or `--app`, or `--uninstall`) and `installer/linux/lib.sh`, tested by `tests/linux-systemd.test.mjs` with a fake `systemctl` (in the tooling suite of `npm test`). The script was written before its tests. To see the tests fail, they were then run without `lib.sh`, and 7 of 8 failed.

## Manual check (done 2026-12-19)

On Ubuntu under WSL (systemd 255, arm64), with a node published from this checkout for `linux-arm64`:

1. `install.sh --app ~/.local/lib/tutti-node` printed `tutti-node is active`, and `systemd-analyze --user verify` passed. The first attempt failed with "WorkingDirectory= path is not absolute": systemd refuses quotes there. That is fixed and tested.
2. `kill -9` on the main process: systemd restarted it in 2.4 s. The log showed it join the mesh again, and `GET /api/health` answered 200.
3. `systemctl --user stop tutti-node` ran the graceful stop ("Application is shutting down…", then "Stopped").
4. `install.sh --uninstall` removed the unit (`is-enabled` → `not-found`). The test data was then deleted.

Not checked: L2-031 AC3 (`git ls-remote` against a private repository under the service).
