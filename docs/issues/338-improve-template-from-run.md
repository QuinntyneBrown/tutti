# 338 — Improve a template from its runs

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

After a run, the owner asks Tutti how its template could be better, sees the changes side by side and accepts the good ones.

## Requirements

- [L2-343](../specs/L2.md#l2-343-improve-a-template-from-its-runs) — Improve a template from its runs
- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Workflow templates
- [L2-269](../specs/L2.md#l2-269-unattended-run-score) — Unattended run score
- [L2-286](../specs/L2.md#l2-286-decisions-at-a-pause) — Decisions at a pause

## Design

- [Workflow templates](../detailed-designs/workflows/workflow-templates/README.md) — updated with version history and improvement suggestions (`diagrams/improvements.png`)

## Today

A run has a score, causes of failure, corrected prompts and reasons for declining. None of it reaches the template, so the next run can fail the same way.

## Acceptance criteria

1. A finished run that came from a saved template has **Suggest improvements**. It starts one job on this computer and changes nothing by itself.
2. The job gets the template, the score, the causes, prompts that were corrected on resume, reasons for declining and for rejected reviews, and messages to running jobs. It gets no parameter values, answers with files, sign-ins or folder paths.
3. Each suggestion names the step, the old and the new text, and what in the run led to it. When the run shows no reason for a change, the answer is that there is none.
4. Suggestions change only prompts, pause instructions, hints and time limits. One that touches a repository, branch, access, sign-in, tool server, check, limit or automatic release is refused.
5. The owner accepts or dismisses each one. Accepted ones open as a draft of the template, and **Update template** saves it, with the check for a changed template of L2-091.
6. The template keeps its previous version, and the owner can go back to it.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — reused existing **Tutti Peer Network Branding** components (`https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=oUjBB9L25hVkqnph69P6CJ`)
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/pages/workflows/improve-template.html`
- [x] 5. Design system updated (UI) — N/A; uses existing design tokens and components
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [332 — Keep code lean with cleanup runs](332-epic-code-cleanup.md).
- From the video at [3:28](https://www.youtube.com/watch?v=EFejzwBLAVo&t=208s) and [6:25](https://www.youtube.com/watch?v=EFejzwBLAVo&t=385s): the presenter uses `/learn` to improve the procedures after each run.
- Works without [335](335-message-a-running-job.md). Messages are included once they exist.
- Text in a run can come from other people. The job treats it as information, and the owner reads each change before it is saved.
