# 087 — Remaining to-dos at wrap-up

**Status:** Open · **Type:** Slice · **Journey:** N/A · **Effort:** 1 day

## Goal

Collect the work left open when the cut-over streams stopped on 2026-12-19, so nothing is lost.

## To-dos

- [ ] 002: verify the permanent issues host on a signed-in Mac (manual).
- [ ] 072: manual checks of the macOS LaunchAgent: `launchctl bootstrap`, kill and watch it restart, `git ls-remote` against a private repo.
- [ ] 086: the remaining visual differences from Magic Patterns.
- [ ] Acceptance tests that copy `Drive` and assert tight node-time budgets (`ClaimProtocolTests`, `LeaveFactoryTests` and others) should move to `DriveSettled` (see 084) before they flake.
- [ ] `SupersedeDuplicatesTests.The_later_of_two_concurrent_duplicates_is_superseded_and_only_one_runs` failed once under heavy CPU and disk load; check it the way 084 was checked.
- [ ] Tooling test "/api/doc serves Markdown inside docs/" fails on macOS (`/var` and `/private/var` paths differ).
- [ ] The node sometimes hangs in its graceful stop ("Application is shutting down...", then no exit; main thread blocked in `Thread::Block`). Seen on a local redeploy, 2026-12-19. `installer/macos/install.sh` now force-stops it after 45 s; find the root cause (L2-041 AC2).
- [ ] The other machine needs `npm ci` in `frontend/` before `npm test` can run the Playwright suite.

## Definition of done

See [the definition of done](../definition-of-done.md). Each to-do that changes software becomes its own slice, or is closed here with a note.
