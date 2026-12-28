# 345 — Remove job kinds and show target repositories on Jobs

**Status:** Completed · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

## Goal

Queue work without classifying it. See the GitHub repository each job targets directly on the board.

## Requirements

- [L2-308](../specs/L2.md#l2-308-target-repository-on-the-job-page) and [L2-309](../specs/L2.md#l2-309-jobs-without-classification-and-repository-visibility)

## Design

- [Magic Patterns board and dialogs](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK), [detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) and [workflow editor](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [Factory mock](../mocks/pages/factory/default.html) and [job list](../design-system/components/job-list.html)
- [Detailed design](../detailed-designs/web-ui/job-board/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The first acceptance run rejected a title and prompt with HTTP 400. The board test also failed to render a supplied target. The migration rebuilds deduplication identities and upgrades scheduled requests. Existing workflow files retain pauses and nested workflows. Only the owner API resolves repositories, after paging. The row continues to open the job page, where the GitHub link lives.

The owner requires a new remotely verified commit for every git:publish job. A retry can recover the same job's earlier verified push.
