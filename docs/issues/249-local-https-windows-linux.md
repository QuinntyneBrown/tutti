# 249 — Serve https://tutti.local on Windows and Linux installs

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 2 days

## Goal

When Tutti is installed on a Windows or Linux computer, opening `https://tutti.local` in a browser or running `tutti` from a terminal reaches that computer's own node over a trusted local HTTPS certificate, matching macOS.

## Requirements

- [L2-058](../specs/L2.md#l2-058-local-install-at-httpstuttilocal) — Local install at https://tutti.local (AC1, AC2, AC6–AC10)
- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle (AC1–AC2)
- [L2-042](../specs/L2.md#l2-042-local-web-host) — Local web host (AC1)

## Design

- [Local HTTPS on Windows and Linux](../detailed-designs/service/local-https/README.md)
- [Windows logon task and tray](../detailed-designs/service/windows/README.md)
- [Linux systemd user unit](../detailed-designs/service/linux/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: installer, tray, and local HTTPS gateway change only; no web UI screens or dialogs change
- [x] 4. HTML mocks match the design (UI) — N/A: no web UI change
- [x] 5. Design system updated (UI) — N/A: no design system component or token changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Requested on 2026-12-22: get `https://tutti.local` working on the other computers (Windows and Linux installs) so each computer serves its own local Tutti over trusted HTTPS like macOS, and push to GitHub.
- Reuses `scripts/lib/gateway.mjs` across all three operating systems (loopback-only bind `127.0.0.1`, ports 443 and 80, Host and Origin checks, HSTS, HTTP 308 redirect, case-insensitive Windows direct-run check).
- Windows generates its local CA and server certificate purely through .NET cryptography in PowerShell (both PowerShell 7 and Windows PowerShell 5.1 with PKCS#1 RSA DER fallback, no `openssl` dependency), supervises the gateway beside `Tutti.Node.exe` inside `Tutti.Tray.exe`'s Windows job object, and combines the mesh firewall rule, `hosts` entry, and `LocalMachine\Root` CA trust into one elevated step.
- Linux generates its local CA and server certificate with `openssl`, installs `/etc/systemd/system/tutti-gateway.service` running as the signed-in user with `AmbientCapabilities=CAP_NET_BIND_SERVICE`, `CapabilityBoundingSet=CAP_NET_BIND_SERVICE` and `NoNewPrivileges=yes`, updates `/etc/hosts`, and trusts the CA in the system trust store and user NSS database when `certutil` is available.
- Automated verification on macOS (`npm test`, exit 0): tooling 121 passed / 14 Windows-only skipped (including `tests/windows-local-https.test.mjs` 5/5 via `pwsh` + real `gateway.mjs` TLS, `tests/linux-local-https.test.mjs` 5/5 + real `gateway.mjs` TLS, `tests/gateway.test.mjs` 12/12), .NET 795 passed (37 unit including `GatewayConfigTests`, 755 acceptance, 3 benchmarks; `Tutti.Tray` built cleanly), Angular 691 passed, Playwright 180 passed.
- Physical check on Windows and Linux hosts has not yet been run from this Mac; run `git pull` and `.\installer\windows\install.ps1` (Windows) or `./installer/linux/install.sh` (Linux) on each target machine once active jobs finish.
