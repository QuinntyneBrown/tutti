# 333 — Fail a review job that changed the code

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

A step marked **Review only** can't pass on changes of its own. If its agent edits, commits or pushes anything, the step fails and says what changed.

## Requirements

- [L2-338](../specs/L2.md#l2-338-fail-a-review-job-that-changed-the-code) — Fail a review job that changed the code
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-112](../specs/L2.md#l2-112-require-evidence-before-reporting-a-verification-job-passed) — Require evidence before reporting a verification job passed
- [L2-288](../specs/L2.md#l2-288-local-folders-for-jobs) — Local folders for jobs (has the same limit: it prevents mistakes, not misuse)

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=oUjBB9L25hVkqnph69P6CJ) (reuses existing `tutti-checkbox`, `tutti-inline-message` and `tutti-description-list`) · [Workflow mock](../mocks/pages/workflows/review-only.html) · [Job detail mock](../mocks/pages/job-detail/review-modified.html)
- [Job workspace](../detailed-designs/agents/job-workspace/README.md#review-only-verification-l2-338)

## Today

A review is told in its prompt what to do, and branch publishing is off for it. Tutti doesn't check whether the agent changed files or pushed by itself.

## Acceptance criteria

1. A job card in the workflow editor has **Review only**. It needs a repository, and can't be combined with **Push branch** or merging. Templates, copies and workflow files keep it.
2. The reviews that Tutti creates itself for a reviewed task list are always review only.
3. When the agent ends, its worker compares the checkout with how it started. Changed, added or deleted files that Git tracks or would track, and new commits, fail the job with a cause of its own, and the job's page lists the files. Ignored files, such as build output, don't count.
4. When the target branch on the remote has a new commit that came from this checkout, the job fails and names the commit. Tutti doesn't undo it.
5. Steps after a failed review don't start. A retry starts from a clean checkout, not the changed one.
6. The report and published files of the review are kept, also when it fails.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — reuses existing Tutti Peer Network Branding components
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, no new component or token added
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [332 — Keep code lean with cleanup runs](332-epic-code-cleanup.md).
- From the video at [5:13](https://www.youtube.com/watch?v=EFejzwBLAVo&t=313s): the reviewers there get only tools that read.
- Agents keep their full permissions. The critical rule in `AGENTS.md` forbids sandbox and tool-restricting flags, so Tutti checks the result instead of limiting the agent. Say in the editor that this catches mistakes and can't prevent them.
