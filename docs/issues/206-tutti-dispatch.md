# 206 — Run Software Development for Tutti Dispatch

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Use the saved Software Development template to deliver and test the independent public [Tutti Dispatch](https://github.com/QuinntyneBrown/tutti-dispatch) project.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Launch a copy
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Generate implementation jobs

## Design

- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements — N/A, existing workflow operation
- [x] 2. Journeys — N/A, J24 unchanged
- [x] 3. Magic Patterns — N/A, no changes to Tutti screens
- [x] 4. HTML mocks — N/A, no changes to Tutti screens
- [x] 5. Design system — N/A, no changes to Tutti screens
- [x] 6. Detailed design — N/A, local run only
- [x] 7. Verify the run, generated work, public repository and tests
- [x] 8. Record results and push to main

## Notes

Keep the saved template intact. Track application requirements, design, issues and acceptance tests in the separate Dispatch repository. As in [172](172-rerun-twirl-learn.md), the coordinator handles publication and integrates files from isolated job workspaces.

Started a [copy of revision 7](https://tutti.local/workflows/f8416368-7b65-4258-9d02-81463cb62a65) of Software Development. The 12 cards retain their dependencies and automatic implementation task generation. The coordinator created the public repository from bozza, created the [Magic Patterns design](https://www.magicpatterns.com/os/dwmg5h7uEto7UKdTWDrc7E?file=c5jbDAHNsXNxZ64dDENjmT) and handled integration. Workers return files through Tutti's artifact store. The run uses a supplied brief and explicit repository name.

The [Dispatch suite](https://github.com/QuinntyneBrown/tutti-dispatch/blob/main/docs/verification.md) covers the board, authenticated outbound connector and browser journeys. A local HTTPS reverse proxy check paired the real node, verified Software Development input metadata, held an unreleased idea in Backlog and revoked the connector.

All 12 cards and three generated implementation jobs succeeded. Reopening the saved template returned the original definition and revision. The generated release, eligibility and progress modules and their 61 tests are integrated in [Dispatch on main](https://github.com/QuinntyneBrown/tutti-dispatch/commit/d5fc0eb163739048c3385cc0c172e758e5d8bed5). The public archive passed npm ci, all 83 tests, 216 layout checks, 34 mock states, 19 design-system pages and 22 contrast checks.

The live connector submitted a parameterized workflow and a standalone job to Tutti. Both succeeded. Removed the temporary template. The standalone summary contained execution details, so Dispatch now shares only opted-in text answers and excludes known summary fallbacks. Replaying both results through the filter returned only the test answer.

Tutti npm test passed with SDK 10.0.405, including 718 acceptance and 180 browser tests. All 16 opt-in integration tests passed separately. The first run used SDK 10.0.402 and could not start the .NET suite. No Tutti runtime change was needed.
