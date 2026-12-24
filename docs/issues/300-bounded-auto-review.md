# 300 — Release review holds automatically within limits

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

Parallel Epics keeps correcting rejected work overnight and reaches its final verification without a click.

## Requirements

- [L2-277](../specs/L2.md#l2-277-release-reviews-automatically) — Release reviews automatically
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-113](../specs/L2.md#l2-113-github-publication-checkpoints) — GitHub publication checkpoints

## Design

- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Acceptance criteria

1. Before starting, the owner can allow automatic release for: the first task list, extra correction rounds (0 to 5) and the final verification. All are off by default.
2. Given an allowance remains, when a hold appears, then release it and record who or what approved it.
3. Given the same item is rejected twice for substantially the same reason, or an allowance is spent, then hold that item for the owner. Unrelated work continues.
4. Automatic release never changes a review decision, skips a review or accepts missing evidence.
5. A deliberate cancellation always needs the owner, as today.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing checkbox, select and inline message
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [301](301-integrate-accepted-changes.md).

What the code does today, read at `484e950` (0.1.215):

- `IssueReview` sets `Hold` after every third attempt (`AttemptsPerRound = 3`), on any rejected verification and always on the final verification. Each one waits for **Review tasks**, however late it is.
- Final verification should be released automatically only when slice 301 has integrated the accepted work.

## Result

Shipped as [L2-277](../specs/L2.md#l2-277-release-reviews-automatically).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), states options and release-held.
