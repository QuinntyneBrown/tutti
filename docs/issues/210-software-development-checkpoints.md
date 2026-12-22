# 210 — Publish tested GitHub commits throughout Software Development

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

Publish each ready change during the [Software Development workflow](https://tutti.local/workflows/new?template=824ddf00-eef0-4fc6-a61d-0f63e6b56972). Carry the same instructions into every implementation job and require evidence of the GitHub revision and checks before accepting success.

## Requirements

- [L2-113 — GitHub publication checkpoints](../specs/L2.md#l2-113-github-publication-checkpoints)
- [L2-093 — Jobs from workflow tasks](../specs/L2.md#l2-093-jobs-from-workflow-tasks)

## Design

- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md#github-publication-checkpoints)
- [Software Development](../workflows/README.md#software-development)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A, no interface change
- [x] 4. HTML mocks match the design — N/A, no interface change
- [x] 5. Design system updated — N/A, no interface change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing and `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated and pushed to `main`

## Notes

The saved template and the [downloadable copy](../workflows/software-development.workflow.json) start with the same twelve jobs and four inputs. Keep the existing graph, account checks, repository visibility, workspace limits and automatic issue generation. Keep existing run definitions. A moving branch can otherwise leave an independent review retrying a stale submission. A valid review of a different revision shall send the prior change back for a fresh submission. The interval applies to active work. A failed test or a review hold can delay a push.

The first acceptance checks reproduced three failures. The previous template lacked the shared policy, a text answer could report success without a GitHub revision and a valid review on a new commit left the old submission in place. A separate check caught the generator rejecting its new evidence before dispatch.

The updated tests cover all twelve resolved cards, ordinary and generated worker answers, automatic and reviewed batches, failed publication, unchanged revisions, oversized prompts and stale submissions. `TUTTI_INTEGRATION=1 npm test` passed on macOS, including 735 acceptance tests, 17 integration tests and 180 browser tests. The tooling suite skipped 14 Windows-only cases. The agent checks the GitHub branch and Tutti validates the reported records. No background job pushes changes.
