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
