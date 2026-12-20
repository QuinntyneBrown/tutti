# 131 — Serve the Issues Viewer at issues.tutti.local from the installed gateway

**Status:** Completed · **Type:** Slice · **Journey:** J01 · **Effort:** 1 day

## Goal

On a Mac where Tutti is installed, `https://issues.tutti.local` shows the Issues Viewer with no extra setup: no `sudo`, no `mkcert`, and no second gateway competing with the installed one for ports 80 and 443. Editing an issue republishes the site within seconds.

## Requirements

- [L2-002](../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host) — Serve the Issues Viewer as a loopback virtual host (new AC5)
- [L2-003](../specs/L2.md#l2-003-synchronise-the-issues-site-automatically) — Synchronise the issues site automatically (new AC5)

## Design

- [Issues Viewer design](../detailed-designs/developer-tooling/issues-viewer/README.md), section "On the installed gateway".
- The installer (`installer/macos/install.sh`, L2-058) already runs the gateway, which contains the Issues Viewer handler. It now turns that handler on for `issues.<host>`, adds that name to the certificate the gateway keeps (`network.pem`, from Tutti's local authority, which the installer already trusts), publishes the name over Bonjour as `127.0.0.1`, and installs a LaunchAgent that republishes the site when an issue changes.
- `scripts/deploy` and its `com.tutti.*` agents stay for a Mac without the installer.

## Depends on

- [088 — Local install at https://tutti.local](088-local-install-tutti-local.md)
- [114 — A certificate for the Mac's network name](114-certificate-for-network-name.md)

## Scope

- `render_gateway_plist` takes the issues site and sets `TUTTI_ISSUES_HOSTNAME=issues.<host>` and `TUTTI_ISSUES_ROOT`.
- The gateway asks the certificate keeper to name `issues.<host>` too; `issue_network_cert` takes extra names. A certificate without the name is issued again when the gateway starts.
- `render_mdns_plist` takes a label and a service name; the installer adds `to.tutti.issues-mdns` for `issues.<host>`.
- `render_issues_site_plist`: the LaunchAgent `to.tutti.issues-sync`, which runs `scripts/sync-issues.sh` when `docs/issues`, `docs/journeys.md` or `tools/issues-viewer` change.
- `scripts/sync-issues.sh --target` prints where it publishes, so the installer, the agent and the git hooks use the same folder.
- `uninstall.sh` removes the two new agents.
- `docs/hosting-macos.md` leads with the installed host.

## Out of scope

- The Windows and Linux installers.
- Changing `scripts/deploy`.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-002 AC5**: Given the installer has run with its default host, then the gateway's LaunchAgent sets `TUTTI_ISSUES_HOSTNAME=issues.tutti.local` and `TUTTI_ISSUES_ROOT` to the folder `scripts/sync-issues.sh --target` prints, a LaunchAgent publishes `issues.tutti.local` as `127.0.0.1` over Bonjour, and the installer prints `https://issues.tutti.local/`.
- **L2-002 AC5**: Given a gateway with the issues host and Tutti's local authority, when `https://issues.tutti.local` is requested, then it answers with a certificate from that authority naming `issues.tutti.local`. A certificate kept from before, without that name, is issued again when the gateway starts.
- **L2-003 AC5**: Given the installer has run, then the LaunchAgent `to.tutti.issues-sync` runs `scripts/sync-issues.sh` when `docs/issues`, `docs/journeys.md` or `tools/issues-viewer` change, with a `ThrottleInterval` of 1 second, and the site is published once at install. `uninstall.sh` removes both new agents.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no change to any screen; the Issues Viewer is served as it is
- [x] 4. HTML mocks match the design (UI) — N/A: no change to any screen
- [x] 5. Design system updated (UI) — N/A: no change to any screen
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Raised on 2026-12-20 while closing [002](002-verify-issues-host-on-macos.md). Following `docs/hosting-macos.md` as written needed `sudo` for `/etc/hosts`, `mkcert` trusted system-wide, and a second gateway (`com.tutti.gateway`) on ports 80 and 443, which the installed gateway (`to.tutti.gateway`) already holds. The owner chose to serve the issues host from the installed gateway instead.
- Tests: `tests/issues-host-installed.test.mjs` (9 tests: `sync-issues.sh --target`, the installer and uninstaller in a sandbox with `launchctl` stubbed, and a real gateway with Tutti's authority). All failed first for the expected reason, apart from the `--no-https` guard, which has nothing to serve either way.
- The checks on this Mac with the real install are [002](002-verify-issues-host-on-macos.md)'s.
- A two-label Bonjour name was checked first: `dns-sd -P` with `probe-issues.tutti.local` resolved to `127.0.0.1` on this Mac, and the installed gateway answered it.
