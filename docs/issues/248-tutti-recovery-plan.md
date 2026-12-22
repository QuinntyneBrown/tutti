# 248 — Tutti recovery plan

**Status:** Open · **Type:** Operations · **Journey:** Node installation and job delivery

## Goal

Restore reliable delivery from the Mac, M5 and the Windows laptop.

## Requirements

- [L2-058](../specs/L2.md) — Local deployment and version checks.
- L2-025 AC5–6 — lease protection during temporary interruptions.
- L2-030 AC9 and L2-113 AC7 — implementation publication.

## Design

Use the existing installers and verify each running service independently.

## Definition of done

- [ ] 1. Fix Mac deployment failures and install matching versions everywhere.
- [x] 2. Prevent active jobs from expiring during temporary network interruptions.
- [ ] 3. Verify Git authentication and push permissions on every computer.
- [x] 4. Require verified GitHub commits before marking implementation jobs successful.
- [ ] 5. Complete one real issue per computer and independently verify each push.

## Notes

For step one, keep the existing Baton HTTPS gateway on the Mac.
Run `scripts/deploy-local --force --no-https` from the selected clean checkout.
Wait for active jobs to finish before restarting each worker.
Compare the Mac health response and both fresh peer versions.
Record the shared version and source commit before closing step one.

For steps three and five, use each worker’s installed Git CLI.
Record the job, computer, issue and commit verified on Tutti’s main branch.

## Recovery evidence on 2026-12-22

- J16 and L2-058 AC11 cover [Mac deployment recovery](../detailed-designs/service/macos/README.md#recovery-after-an-interrupted-upgrade). No UI change. With the worker idle, a clean install of `c942942` using `--force --no-https` returned version 0.1.159 through Baton. The stale directory lock was empty. A new regression test reproduced recording a deployment against the wrong version and now passes. Set `git config --local tutti.externalGateway true` in checkouts sharing a gateway.
- Mac worker Quinntynes-MacBook-Pro, job `65975b7f-c3a3-4be4-a8b5-8153774bb5b4`, issue 233. Independently fetched and confirmed `4cbb533c2d66cc52cfe997d02e8bb5fcf0212064` on `origin/main`.
- Step 2 follows [246](246-protect-interrupted-work.md) and J14. Lease tests cover isolated observers, delayed heartbeats with fresh announcements, and recovery when a worker actually disappears. A worker silent on both channels for more than 20 seconds remains eligible for recovery.
- Step 4 follows J08 and the [publication design](../detailed-designs/agents/agent-profiles/README.md#verification-before-success). No UI change. Five worker cases failed before the fix. All 120 focused worker, workflow and lease tests passed afterwards. The seven real Git workspace tests include a stale tracking ref, an unpublished local commit, a changed origin URL and a later push on the same branch.
- LAPTOP-C0RT0N4M completed Git identity, fetch and dry-run checks for job `884d5f78-d8a1-4c85-85e2-2a3e379bfb9d` (087). A dry run alone does not establish a published issue.
