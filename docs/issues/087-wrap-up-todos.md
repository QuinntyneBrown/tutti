# 087 — Remaining to-dos at wrap-up

**Status:** Open · **Type:** Slice · **Journey:** N/A · **Effort:** 1 day

## Goal

Collect the work left open when the cut-over streams stopped on 2026-12-19, so nothing is lost.

## To-dos

- [x] 002: verify the permanent issues host on a signed-in Mac (manual).
- [ ] 072: manual checks of the macOS LaunchAgent: `launchctl bootstrap`, kill and watch it restart, `git ls-remote` against a private repo.
- [ ] 086: the remaining visual differences from Magic Patterns.
- [x] Acceptance tests that copy `Drive` and assert tight node-time budgets (`ClaimProtocolTests`, `LeaveFactoryTests` and others) should move to `DriveSettled` (see 084) before they flake.
- [x] `SupersedeDuplicatesTests.The_later_of_two_concurrent_duplicates_is_superseded_and_only_one_runs` failed once under heavy CPU and disk load; check it the way 084 was checked.
- [x] Tooling test "/api/doc serves Markdown inside docs/" fails on macOS (`/var` and `/private/var` paths differ).
- [x] The node sometimes hangs in its graceful stop ("Application is shutting down...", then no exit; main thread blocked in `Thread::Block`). Seen on a local redeploy, 2026-12-19. `installer/macos/install.sh` now force-stops it after 45 s; find the root cause (L2-041 AC2).
- [ ] The other machine needs `npm ci` in `frontend/` before `npm test` can run the Playwright suite.

## Definition of done

See [the definition of done](../definition-of-done.md). Each to-do that changes software becomes its own slice, or is closed here with a note.

## Test scope

L1-019 and L2-057 AC8 cover the test harness. Journey effort and completion stay unchanged because this work affects only acceptance tests. Steps 3–5 are N/A because no screen changes.

## Evidence on 2026-12-22

- [002](002-verify-issues-host-on-macos.md) records the signed-in Mac check on December 20, including HTTPS, live edits and hook sync. No installed service was exercised here.
- A 400 ms real wait consumed 3.54 s of node time with the old driver. The regression now passes. Claims, leave, client replication, dependencies, idempotency, ledger replication and both peer output paths share the [084](084-flaky-ledger-replication-tests.md) settling rule for one- and two-second budgets. All original deadlines remain. The focused run passed 39/39, including supersession, lifecycle and shutdown with live readers.
- [130](130-flaky-messaging-and-supersede-tests.md) reproduced the concurrent duplicate failure. Replication could beat the second post. Simulated latency keeps the posts concurrent and a settled wait checks replication. The recorded load run passed 80/80.
- The viewer handler already computes the returned path relative to the real root. All 14 tests in `tests/issues-viewer-handler.test.mjs` passed on macOS, including both path forms and escaping symlinks.
- [185](185-restart-with-live-streams.md) identified a graceful stop blocker. HTTP streams waited for their readers before the worker could shut down. They now observe host shutdown. That issue records four successful exit-code-zero trials. The original December stack alone cannot establish whether it had another cause.
- [072](072-macos-launch-agent.md) still requires live verification. [086](086-remaining-ui-parity-differences.md) is tracked separately. Lockfile installs here cover only this disposable checkout. The other machine remains unverified.
