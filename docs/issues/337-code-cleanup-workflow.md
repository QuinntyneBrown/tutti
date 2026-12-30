# 337 — Share a workflow that removes outdated code

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

The owner runs one shared workflow on a repository. It finds code that is no longer needed, shows what it would remove, removes what the owner approves and reports the result.

## Requirements

- [L2-342](../specs/L2.md#l2-342-share-a-workflow-that-removes-outdated-code) — Share a workflow that removes outdated code
- [L2-286](../specs/L2.md#l2-286-decisions-at-a-pause) — Decisions at a pause
- [L2-287](../specs/L2.md#l2-287-files-from-earlier-steps) — Files from earlier steps
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-278](../specs/L2.md#l2-278-merge-accepted-changes) — Merge accepted changes

## Design

- [Workflows guide](../workflows/README.md#code-cleanup) · [Workflow file](../workflows/code-cleanup.workflow.json) · [Example policy](../workflows/support-policy.example.yaml)

## Today

The shared workflows add code or run other apps. None removes code, and no file tells an agent which versions a project still supports.

## Acceptance criteria

1. `docs/workflows/code-cleanup.workflow.json` asks for a repository and a branch, and works for any language. It is listed in `docs/workflows/README.md` with a guide.
2. The repository can have a support policy, `.agents/support-policy.yaml`: the oldest supported version of each platform, how many days without a change make a file worth checking, and paths that must stay. A documented example is included. Without a policy, the first step proposes one, and nothing is removed until the owner approves it.
3. The first step changes nothing. It lists each candidate with its place, the kind (old version check, replaced package, unused code or duplicate), the evidence, the risk and the lines saved. Age alone is never enough: a file that is only old is listed as a question.
4. The owner chooses candidates at a pause, and can send the list back with a reason.
5. Approved work is split by part of the repository so that jobs don't edit the same files. Each change removes or replaces, adds no features, and gets its own review by another job.
6. Code marked `@stable` with a reason is left alone. A fallback that is still needed gets `@remove-when` with its condition, such as `node >= 22`, and later runs look for conditions that are now met.
7. The last step publishes `cleanup-report.md`: lines and packages before and after, what was removed and why, what was kept, and what can go next with its condition. Figures come from Git, not from estimates.
8. Running it again without new candidates ends without a change, and the report says so.
9. Tests cover the file with a fake agent and a small repository: approved, declined, nothing found, and a rejected review. One run on a real repository is recorded in this issue.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, workflow files only
- [x] 4. HTML mocks match the design (UI) — N/A, workflow files only
- [x] 5. Design system updated (UI) — N/A, workflow files only
- [x] 6. Detailed design written — documented in `docs/workflows/README.md#code-cleanup`
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Verified upload, pause/send-back, no-op handling, and `review-modified` failure guard in `CodeCleanupWorkflowTests` (3/3 passing). Running this workflow caught and fixed a `filesFrom` schema constraint (`filesFrom` cannot be set on pause cards and must reference direct `after` steps).
- Real repository run against `QuinntyneBrown/tutti` is tracked in [339](339-clean-up-tutti.md).

## Notes

- Parent epic [332 — Keep code lean with cleanup runs](332-epic-code-cleanup.md).
- Needs [333](333-review-jobs-change-nothing.md) and [334](334-command-checks.md). [336](336-monthly-schedules.md) lets it run every month.
- From the video at [1:57](https://www.youtube.com/watch?v=EFejzwBLAVo&t=117s) for the policy, [2:43](https://www.youtube.com/watch?v=EFejzwBLAVo&t=163s) for the four phases and [6:44](https://www.youtube.com/watch?v=EFejzwBLAVo&t=404s) for the report.
- The demo there makes its changes without asking first. Here the owner approves the list, as in [316](316-studio-journey-templates.md).
- Names of the file and markers can change in the design. The demo uses `.agents/platform-targets.yaml` and `@stability stable-critical`.
