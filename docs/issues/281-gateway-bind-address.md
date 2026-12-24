# 281 — Keep a free loopback address for the Windows gateway

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 1 day

## Goal

On Windows, `https://tutti.local` keeps working when another app already holds `127.0.0.1:443` or `127.0.0.1:80`, and running the installer again never moves the gateway back onto an address it can't use.

## Requirements

- [L2-058](../specs/L2.md#l2-058-local-install-at-httpstuttilocal) — Local install at https://tutti.local (AC12)

## Design

- [Local HTTPS on Windows and Linux](../detailed-designs/service/local-https/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: installer change only; no web UI screens or dialogs change
- [x] 4. HTML mocks match the design (UI) — N/A: no web UI change
- [x] 5. Design system updated (UI) — N/A: no design system component or token changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Found on 2026-12-23 on `LAPTOP-C0RT0N4M`. Another app (`fonti`) listens on `127.0.0.1:443` and `127.0.0.1:80`. `Write-TuttiGatewayConfig` always wrote `"bindAddress": "127.0.0.1"`, so the tray's gateway exited with `EADDRINUSE` every few seconds (565 restarts in `tray.log`), and a hand-made "Tutti Gateway" logon task served `tutti.local` on `127.77.0.1` instead.
- The fix by hand was `"bindAddress": "127.77.0.1"` in the installed `gateway.json`. The user asked that the next install not undo it.
- The installer also added `127.0.0.1 tutti.local # Added by Tutti` after the hand-made `127.77.0.1 tutti.local` line. When nothing answered on `127.77.0.1`, browsers fell through to `127.0.0.1` and reached the other app, which answered `403`.
- Out of scope: Linux keeps `127.0.0.1` (`TUTTI_GATEWAY_BIND` in the systemd unit); no conflict has been reported there.
- Verification: `tests/windows-local-https.test.mjs`, `tests/windows-firewall.test.mjs`, `tests/windows-logon-task.test.mjs`, and `tests/gateway.test.mjs` passed (33/33) both sandboxed and on `LAPTOP-C0RT0N4M`; `npm test` passed (371/1856 pre-push cases across tooling, .NET unit & acceptance, Angular, and Playwright). Live probe on `LAPTOP-C0RT0N4M` confirmed `127.0.0.1` is detected as occupied (`fonti.exe`), `127.77.0.1` is detected as owned by Tutti's gateway, `Resolve-TuttiGatewayBindAddress` picks `127.77.0.1` for both existing and fresh installs, and `Test-TuttiHostsHasEntry` flags the stale `127.0.0.1 tutti.local # Added by Tutti` line for cleanup on the next install.
