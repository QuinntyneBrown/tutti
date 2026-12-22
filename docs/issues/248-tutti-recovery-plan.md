# 248 — Tutti recovery plan

**Status:** Open · **Type:** Operations · **Journey:** Node installation and job delivery

## Goal

Restore reliable delivery from the Mac, M5 and the Windows laptop.

## Requirements

- [L2-058](../specs/L2.md) — Local deployment and version checks.

## Design

Use the existing installers and verify each running service independently.

## Definition of done

- [ ] 1. Fix Mac deployment failures and install matching versions everywhere.
- [ ] 2. Prevent active jobs from expiring during temporary network interruptions.
- [ ] 3. Verify Git authentication and push permissions on every computer.
- [ ] 4. Require verified GitHub commits before marking implementation jobs successful.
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
