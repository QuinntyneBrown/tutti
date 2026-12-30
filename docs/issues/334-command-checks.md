# 334 — Let a command decide whether a step passed

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

The owner adds a command, such as `npm test`, to a step. Tutti runs it after the agent ends, and its exit code decides, not the agent's word.

## Requirements

- [L2-339](../specs/L2.md#l2-339-let-a-command-decide-whether-a-step-passed) — Let a command decide whether a step passed
- [L2-112](../specs/L2.md#l2-112-require-evidence-before-reporting-a-verification-job-passed) — Require evidence before reporting a verification job passed
- [L2-113](../specs/L2.md#l2-113-github-publication-checkpoints) — GitHub publication checkpoints
- [L2-270](../specs/L2.md#l2-270-automatic-retries) — Automatic retries
- [L2-278](../specs/L2.md#l2-278-merge-accepted-changes) — Merge accepted changes

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=oUjBB9L25hVkqnph69P6CJ) (reuses existing `tutti-inline-message`, `tutti-form-field`, `tutti-text-field`, `tutti-description-list`) · [Workflow mock](../mocks/pages/workflows/step-checks.html) · [Job detail mock](../mocks/pages/job-detail/step-checks.html)
- [Job worker](../detailed-designs/agents/job-worker/README.md#step-command-checks-l2-339)

## Today

Agents run the checks and report them. Tutti verifies pushed commits by itself (L2-113) and the evidence of a verification job (L2-112), but it runs no command of the project.

## Acceptance criteria

1. A job card with a repository can have up to 5 checks, each with a name, a command and a time limit. Templates, copies and workflow files keep them.
2. After the agent ends with success, its worker runs the checks in the job's checkout, in order. Exit code 0 passes. Another code, a time-out or a command that can't start fails the job with the cause `check`, and names the check.
3. The job's page shows each check with its result, duration and output. Output is redacted and limited like the agent's.
4. If a check fails and attempts remain, the next attempt gets the name and the end of the output of the check, and goes on in the same checkout (L2-274).
5. Tutti pushes a job's branch only after its checks pass.
6. Only the owner's workflow sets checks. Task lists, answers at a pause and client programs can't add or change one, and a parameter's value is never put into a command.
7. Opening a workflow file shows its commands for review before anything runs.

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
- From the video at [4:59](https://www.youtube.com/watch?v=EFejzwBLAVo&t=299s): a script, `verify_targets_hook.py --audit`, must report 0 violations before the reviewers start.
- An agent that pushes by itself can still push before the check. The check then fails the step, and later steps don't start.
- Checks run commands with the rights of the Tutti service, as agents already do. The design must cover that.
