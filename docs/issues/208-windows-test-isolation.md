# 208 — Isolate Windows tests from the installed worker

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 0.5 days

## Goal

Developers can run the full suite on a Windows peer without stopping live work. Temporary nodes release their files after shutdown, and the checks work with Windows line endings and timers.

## Requirements

- [L2-057 — Test seams](../specs/L2.md#l2-057-test-seams)

## Design

- [Test seams](../detailed-designs/node-host/test-seams/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A — test isolation only.
- [x] 4. HTML mocks match the design (UI) — N/A — no screen changes.
- [x] 5. Design system updated (UI) — N/A — no visual changes.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing, with `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated, pushed to `main`

## Notes

The Windows test run for [207](207-windows-worker-crash-dialogs.md) stopped the installed tray and requeued an active job. The installer tests replaced Task Scheduler, firewall and PATH operations but still opened the tray's named quit event. The same run exposed SQLite file locks after test host disposal, CRLF-sensitive comparisons and a simulated retry test that spent over a second waiting on Windows timers. Keep the original assertions and deadlines.

## Verification

Both installer checks first failed against an isolated copy with a private event name. After the fix, all 13 installer checks passed and the live tray and node kept their process IDs. A new test reproduced the SQLite lock and now opens the database exclusively after the host exits.

All 17 client example checks passed. The Windows run used Python 3, Git Bash, jq and MSYS2 curl on the test process's `PATH`. MSYS2 curl supports the process substitution used in the examples. The tooling tests ran with `MSYS=winsymlinks:lnk`. These settings apply only to the test run.
