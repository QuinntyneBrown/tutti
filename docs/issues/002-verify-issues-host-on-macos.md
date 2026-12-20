# 002 — Verify the permanent issues host on macOS

**Status:** Open · **Type:** Slice · **Journey:** J01 · **Effort:** 0.5 days

## Goal

Confirm on a real Mac where Tutti is installed that `https://issues.tutti.local`
shows the Issues Viewer over a trusted certificate, and stays current after an
edit to `docs/issues/` without a restart or `sudo`. Since
[131](131-issues-host-on-installed-gateway.md), the installed gateway serves it.

## Requirements

- [L2-002](../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host)
- [L2-003](../specs/L2.md#l2-003-synchronise-the-issues-site-automatically)

## Tasks

- [ ] Install Tutti with `installer/macos/install.sh`, as [hosting on macOS](../hosting-macos.md) says
- [ ] `http://issues.tutti.local` answers `308` to `https://issues.tutti.local` with a trusted certificate
- [ ] Editing an issue updates the footer's deployed time within a few seconds
- [ ] `git commit` and `git pull` republish through `.githooks/`

## Notes

The LaunchAgent and gateway are covered by automated tests on Linux; only the
`launchctl` and keychain steps remain to be checked by hand.
