# 087 — Remaining to-dos at wrap-up

**Status:** Completed · **Type:** Slice · **Journey:** N/A · **Effort:** 1 day

## Goal

Collect the work left open when the cut-over streams stopped on 2026-12-19, so nothing is lost.

## To-dos

- [x] 002: verify the permanent issues host on a signed-in Mac (manual).
- [x] 072: manual checks of the macOS LaunchAgent: `launchctl bootstrap`, kill and watch it restart, `git ls-remote` against a private repo.
- [x] 086: the remaining visual differences from Magic Patterns.
- [x] Acceptance tests that copy `Drive` and assert tight node-time budgets (`ClaimProtocolTests`, `LeaveFactoryTests` and others) should move to `DriveSettled` (see 084) before they flake.
- [x] `SupersedeDuplicatesTests.The_later_of_two_concurrent_duplicates_is_superseded_and_only_one_runs` failed once under heavy CPU and disk load; check it the way 084 was checked.
- [x] Tooling test "/api/doc serves Markdown inside docs/" fails on macOS (`/var` and `/private/var` paths differ).
- [x] The node sometimes hangs in its graceful stop ("Application is shutting down...", then no exit; main thread blocked in `Thread::Block`). Seen on a local redeploy, 2026-12-19. `installer/macos/install.sh` now force-stops it after 45 s; find the root cause (L2-041 AC2).
- [x] The other machine needs `npm ci` in `frontend/` before `npm test` can run the Playwright suite.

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
- [072](072-macos-launch-agent.md) passed on the signed-in Mac. The installer bootstrapped `to.tutti.node` at 0.1.159. Launchctl reported running. With no jobs active, SIGKILL replaced PID 39747 with 39851. A local Tutti announcement arrived after 1.33 s and HTTPS health showed a connected peer after 1.45 s. A temporary Aqua LaunchAgent with the node PATH ran `git ls-remote --exit-code` for a private GitHub HEAD without prompts and was removed.
- LAPTOP-C0RT0N4M job `884d5f78-d8a1-4c85-85e2-2a3e379bfb9d` installed 306 packages with `npm ci` in `frontend/` and discovered 184 Playwright tests across 13 files. Tooling failed on the POSIX URL case and the simulated Linux install even after selecting Git Bash. All 717 Angular tests and 184 Playwright tests passed on the laptop. The initial root run failed in tooling and .NET. The redundant rerun was stopped.
- J16, L1-019 and L2-057 AC9 cover [cross-platform installer checks](../detailed-designs/service/local-https/README.md#cross-platform-installer-checks-087). No UI changes. The new Windows network path case failed on macOS before URL decoding used the target platform. Both focused gateway and installer tests then passed on the Mac.
- M5 job `70f40f61-ebe2-4330-bf86-8e46085f5ea4` verified Git access and reproduced test isolation problems. The worker timed out at 1800 s without publishing. The final fixes were implemented and published from the Mac. Do not attribute this commit to an M5 push for 248.
- [L2-057 AC10](../specs/L2.md) covers the [test fixtures](../detailed-designs/service/local-https/README.md#windows-fixture-isolation-087). New known and hidden Wi-Fi checks failed before the fix. All 17 network and certificate checks then passed on macOS. The installer tests now point uninstall at a temporary app and check its gateway is removed. The Windows-only assertions require a Windows run.
