# 002 — Verify the permanent issues host on macOS

**Status:** Completed · **Type:** Slice · **Journey:** J01 · **Effort:** 0.5 days

## Goal

Confirm on a real Mac where Tutti is installed that `https://issues.tutti.local`
shows the Issues Viewer over a trusted certificate, and stays current after an
edit to `docs/issues/` without a restart or `sudo`. Since
[131](131-issues-host-on-installed-gateway.md), the installed gateway serves it.

## Requirements

- [L2-002](../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host)
- [L2-003](../specs/L2.md#l2-003-synchronise-the-issues-site-automatically)

## Tasks

- [x] Install Tutti with `installer/macos/install.sh`, as [hosting on macOS](../hosting-macos.md) says
- [x] `http://issues.tutti.local` answers `308` to `https://issues.tutti.local` with a trusted certificate
- [x] Editing an issue updates the footer's deployed time within a few seconds
- [x] `git commit` and `git pull` republish through `.githooks/`

## Notes

The LaunchAgent and gateway are covered by automated tests on Linux; only the
`launchctl` and keychain steps remain to be checked by hand.

Checked by hand on 2026-12-20 on a Mac where Tutti is installed, after
[131](131-issues-host-on-installed-gateway.md) deployed as 0.1.47:

- `to.tutti.gateway`, `to.tutti.issues-mdns` and `to.tutti.issues-sync` are
  loaded; `issues.tutti.local` resolves to `127.0.0.1` over Bonjour.
- `http://issues.tutti.local/` answers `308` to `https://issues.tutti.local/`.
  The system curl, which trusts the login keychain, and Chromium, with no
  certificate exceptions, accept `https://issues.tutti.local/`. Its
  certificate is the gateway's `network.pem` from Tutti's local authority, which
  the gateway issued again at start to add `issues.tutti.local`. Answers carry
  `Strict-Transport-Security` and no cookie.
- Editing this issue republished the site in under a second through
  `to.tutti.issues-sync`, with no commit. An open viewer got `change` on
  `/api/events` and its footer's deployed time moved without a reload.
- `.githooks/post-commit` and `.githooks/post-merge`, run as Git runs them,
  each republished the site (a new `.deployed-at`) while the sync agent did not
  run. A `git pull` with nothing new does not run `post-merge`, so the hook was
  run by hand; its automated test is L2-003 AC4.
- The install was the owner's existing one, redeployed by
  `scripts/deploy-local` (which runs `installer/macos/install.sh`), not a fresh
  user account. No `sudo` and no `mkcert` were needed.
