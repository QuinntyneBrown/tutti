# 429 — Auto-commit and push filed issues to origin/main

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

Automatically commit and push newly filed failure and owner issue reports to `origin/main` in an isolated worktree when `Tutti:Issues:Directory` points inside a Git checkout, without touching the user's working tree or triggering a version bump/redeploy loop.

## Requirements

- [L2-345](../specs/L2.md#l2-345-automatic-git-publication-of-filed-issues) — Automatic Git publication of filed issues
- [L2-334](../specs/L2.md#l2-334-job-failure-issues) — Job failure issues

## Design

- [File Tutti issues](../detailed-designs/observability/file-issues/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, backend and installer only, no visible UI changes
- [x] 4. HTML mocks match the design (UI) — N/A, backend and installer only, no visible UI changes
- [x] 5. Design system updated (UI) — N/A, backend and installer only, no visible UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Requested directly by the owner so failure reports filed locally reach `origin/main` automatically.
- Uses an isolated detached temporary Git worktree so unrelated uncommitted or staged changes in the checkout are never modified or committed.
- Commits use `--no-verify` to skip `.githooks/pre-commit` (VERSION bump) and `.githooks/post-commit` (background redeploy).
- Can be disabled with `Tutti__Issues__AutoPublish=false`.
- Source installers configure `Tutti__Issues__Directory` to `<repo>/docs/issues` when installing from a Git checkout containing `docs/issues`.
