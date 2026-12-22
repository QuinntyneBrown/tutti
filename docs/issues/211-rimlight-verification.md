# 211 — Verify the RIMLIGHT Parallel Epics run

**Status:** Closed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Closure — 22 December 2026

The owner requested closure after cancelling the run. The owner API confirmed the workflow status and task list state were both `Cancelled`. No work was restarted. The review record stands at 110 of 111 accepted inputs. Issue 126 and the independent integration decision remain unverified. This closes the tracking issue without certifying the game.

## Original goal

Finish the [RIMLIGHT run](https://tutti.local/workflows/68dff45e-564b-4283-916b-55b85a6d999a) and verify that a fresh checkout of the published game can build and play independently. Preserve accepted work when a worker disconnects.

## Requirements

- [L2-025 — Lease and job heartbeat](../specs/L2.md#l2-025-lease-and-job-heartbeat)
- [L2-093 — Jobs from workflow tasks](../specs/L2.md#l2-093-jobs-from-workflow-tasks)
- [L2-096 — Publish and retain job artifacts](../specs/L2.md#l2-096-publish-and-retain-job-artifacts)

## Design

- [Generated jobs and review](../detailed-designs/workflows/generated-jobs/README.md)
- [Lease recovery](../detailed-designs/lifecycle/lease/README.md)
- [Parallel Epics procedure](../workflows/README.md#parallel-epics)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements — N/A, use the existing workflow and review rules
- [x] 2. Journeys — N/A, J24 is unchanged
- [x] 3. Magic Patterns — N/A, no Tutti interface change
- [x] 4. HTML mocks — N/A, no Tutti interface change
- [x] 5. Design system — N/A, no Tutti interface change
- [x] 6. Detailed design — N/A, operation of the existing workflow
- [x] 7. N/A after cancellation. The original verification criteria were not met.
- [x] 8. Record cancellation, run `npm test` in Tutti and publish the closure to main

## Operator handoff — 22 December 2026

The owner deliberately cancelled run `68dff45e-564b-4283-916b-55b85a6d999a`. The owner node confirmed that both the workflow and the task list were **Cancelled**. Preserve that decision. Do not retry, enqueue or approve work on this run.

Across 13 epics, **110 of 111** inputs passed review and the owner node confirmed their artifact hashes. Slice 125 passed review. RIMLIGHT issue 126 was cancelled and remains the only missing acceptance.

The last verified RIMLIGHT `main` revision was [`e7c398c6cc2a7c1ab0a213cd96b930d88be274af`](https://github.com/QuinntyneBrown/RIMLIGHT/commit/e7c398c6cc2a7c1ab0a213cd96b930d88be274af). Testing of the final candidate was interrupted. The earlier results below do not establish a passing final build or an independent integration decision.

### Evidence still needed if the owner authorizes separate follow-up

1. Obtain a reviewed submission for RIMLIGHT issue 126. Retain the 110 accepted inputs. For all 111, match each review to its submission commit and check the artifact bytes against Tutti’s recorded size and digest.
2. Reconcile the accepted changes with [RIMLIGHT](https://github.com/QuinntyneBrown/RIMLIGHT) main, integrate any missing work and run the game checks. Record results in RIMLIGHT and verify the full published commit SHA against GitHub.
3. Have an independent reviewer build, test and play the game from a fresh checkout of that exact published revision. Record the integration decision, full SHA and supporting results. Keep this run recorded as cancelled regardless of any later outcome.

## Earlier checkpoints

The initial check found 81 accepted reviews. Worker handoffs interrupted some tasks, including the review of the live match. The workflow retried those tasks and kept the accepted results. The original plan called for at least six hours of monitoring and a final decision naming the published revision.

The integrator published the recovered client and the preceding 15 commits at [043c330](https://github.com/QuinntyneBrown/RIMLIGHT/commit/043c3304b2e15db9e12c0666be1af762427b1ef1) after 2 reference checks and 224 frontend tests passed. A fresh GitHub checkout produced the same JavaScript manifest. The next [court selection and Locker checkpoint](https://github.com/QuinntyneBrown/RIMLIGHT/commit/5e12c8fda48a5a90cf2d61bbc72ffbc62f90ac0f) included all 99 inputs accepted by then and passed the same suites.

The review for slice 101 ran on a newer commit than the submission. The correction in [210](210-software-development-checkpoints.md) kept the other accepted inputs and returned the earlier change to the implementer on the configured ref. The saved definition remained intact.

The refreshed submissions for slices 101, 103, 105 and 120 all passed review on `5e12c8f`. A Windows process held a workspace open during review of slice 103. Only the review needed a retry for that interruption. The other accepted work remained available.

The [difficulty, player editor, practice and rematch changes](https://github.com/QuinntyneBrown/RIMLIGHT/commit/31973990f972a683aaad5b9b7bc49e0c0764bfe9) brought the published total to 103 accepted inputs. The [custom roster and training changes](https://github.com/QuinntyneBrown/RIMLIGHT/commit/c42912effa1135b464dec020cfdcd3becb49e494) brought it to 106. Both passed the two reference checks and 224 frontend tests. Checking each remote tip after pushing kept the published revision distinct from the earlier revisions used for individual reviews.

The [Afterhours map](https://github.com/QuinntyneBrown/RIMLIGHT/commit/4e26fc1bfd69f9bcc0852d9df502310ad6a04a20) and [challenge and recruitment changes](https://github.com/QuinntyneBrown/RIMLIGHT/commit/9ccc05d18f249fbd55b84fd93ebee9227e9b9d66) brought the total to 108. In a clean browser profile, the game saved the squad, restored the city, listed both teams in the live box score and resumed after a pause. On a fresh GitHub checkout of the challenge changes, Node 22.15.0 passed the 19 offline checks and all 226 tests. Both Node 22.15.0 and 24.22.0 produced the same 30 JavaScript files.
