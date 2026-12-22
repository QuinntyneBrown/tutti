# 247 — Fail jobs that report a blocker

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 0.5 day

## Goal

Keep a blocked answer from passing a standalone job or publishing its branch.

## Requirements

- [L2-065](../specs/L2.md) — Job output

## Design

- [Detailed design](../detailed-designs/jobs/job-output/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A. Worker only, existing Failed state and summary.
- [x] 4. N/A. Worker only, existing Failed state and summary.
- [x] 5. N/A. Worker only, existing Failed state and summary.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing. All failures from `npm test` passed on rerun.
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The PocketAI worker exited with zero after reporting a blocker. The acceptance test reproduced that false success. A separate owner job with a repository and the git:publish capability verified a real push to main. Ordinary jobs retain their existing sandbox.

The 32 MiB artifact fixture exceeded the default five-second wait in both Debug and Release. Only that fixture waits up to 30 seconds for terminal state. All byte, index and ledger assertions remain unchanged.

The full run passed both Angular suites and all 180 browser checks. Tooling passed with Git Bash and MSYS symlinks. The curl examples passed with MSYS curl and jq. The large log check passed on rerun. The final artifact and output checks passed together (19 tests).
