# 002 — Verify the permanent issues host on macOS

**Status:** Open · **Type:** Slice · **Journey:** J01 · **Effort:** 0.5 days

## Goal

Confirm on a real Mac that `./scripts/deploy` installs `com.tutti.issues-sync`
and `com.tutti.gateway`, and that `https://issues.tutti.qb` stays current after
an edit to `docs/issues/` without a restart or `sudo`.

## Requirements

- [L2-002](../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host)
- [L2-003](../specs/L2.md#l2-003-synchronise-the-issues-site-automatically)

## Tasks

- [ ] Follow [hosting on macOS](../hosting-macos.md) from a clean user account
- [ ] `http://issues.tutti.qb` answers `308` to `https://issues.tutti.qb` with a trusted certificate
- [ ] Editing an issue updates the footer's deployed time within a few seconds
- [ ] `git commit` and `git pull` republish through `.githooks/`

## Notes

The LaunchAgent and gateway are covered by automated tests on Linux; only the
`launchctl` and keychain steps remain to be checked by hand.
