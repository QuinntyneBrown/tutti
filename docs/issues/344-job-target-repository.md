# 344 — Show the target repository on the job page

**Status:** Completed · **Type:** Slice · **Journey:** J10 · **Effort:** 1 day

## Goal

A job's page names the GitHub repository the job works on as `owner/name` and links to it, also when only the prompt says which.

## Requirements

- [L2-308](../specs/L2.md#l2-308-target-repository-on-the-job-page) — Target repository on the job page
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer (AC6)

## Design

- [Magic Patterns · Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V): the Repository fact links `owner/name`; its `repository` control shows `field`, `prompt` and `none`.
- Mocks: [repository field](../mocks/pages/job/default.html), [named in the prompt](../mocks/pages/job/repository-from-prompt.html), [none](../mocks/pages/job/no-repository.html).
- [Description list](../design-system/components/description-list.html)
- [Job page](../detailed-designs/web-ui/job-detail/README.md)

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

- The Repository fact already existed for jobs with a repository field. It showed `owner/repo @ ref` unlinked and put the whole address, including any token in it, in its `title`. The title and the Jobs row now drop the user name and password.
- The node resolves the target, because only it can read a checkout's remote. It reads the git config file and starts no program.
- A prompt that names two repositories shows nothing, even when one of them is only an example. A bare `owner/name` in prose is not read: it can't be told from a relative path.
- A job that ran on another computer resolves only from its repository field or a GitHub address.
- The [node tests](../../backend/tests/Tutti.Acceptance/TargetRepositoryTests.cs) and [page tests](../../frontend/projects/tutti/src/app/target-repository.spec.ts) first failed because `targetRepository` and the link were missing. The [browser test](../../frontend/e2e/target-repository.spec.ts) was added after them, for the link at 320 px.
- The resolver was run over the jobs on M5: the example job `a9e76f33` gives `QuinntyneBrown/tutti-bot`. The installed Tutti was not redeployed from here.

