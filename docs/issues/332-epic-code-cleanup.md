# 332 — Epic: Keep code lean with cleanup runs

**Status:** Open · **Type:** Epic · **Journey:** J24 · **Effort:** 18 days

## Goal

Tutti can remove code as well as add it. The owner runs a cleanup now and then, approves what goes, and can trust the reviews and checks behind it.

## Where this comes from

A review of the video [Build a "software factory" that doesn't produce AI Slop](https://www.youtube.com/watch?v=EFejzwBLAVo) (Google Cloud Tech, 19 November 2026, 9:32), requested by the owner. The whole transcript was read, and the screens were looked at in 14 places. In the demo, one agent reads a policy with supported versions and looks for old code, three work in parallel, three others review, and a report says what was removed.

Compared with the requirements and code at `c85fea32`:

| Idea in the video | Tutti today | Slice |
| --- | --- | --- |
| Reviewers can only read ([5:13](https://www.youtube.com/watch?v=EFejzwBLAVo&t=313s)) | Only the prompt says so, and nothing checks it | [333](333-review-jobs-change-nothing.md) |
| A script decides whether the result passes ([4:59](https://www.youtube.com/watch?v=EFejzwBLAVo&t=299s)) | Agents run the checks and report them | [334](334-command-checks.md) |
| Message a worker that goes wrong ([5:51](https://www.youtube.com/watch?v=EFejzwBLAVo&t=351s)) | Cancel it, or wait until it ends | [335](335-message-a-running-job.md) |
| Run every month ([7:22](https://www.youtube.com/watch?v=EFejzwBLAVo&t=442s)) | Once, hourly, weekly or a fixed interval | [336](336-monthly-schedules.md) |
| A policy, a search for old code and a report ([1:57](https://www.youtube.com/watch?v=EFejzwBLAVo&t=117s)) | No shared workflow removes code | [337](337-code-cleanup-workflow.md) |
| Improve the procedure after each run ([3:28](https://www.youtube.com/watch?v=EFejzwBLAVo&t=208s)) | A run's lessons don't reach its template | [338](338-improve-template-from-run.md) |
| Try it on your own code ([8:51](https://www.youtube.com/watch?v=EFejzwBLAVo&t=531s)) | Tutti has no support policy of its own | [339](339-clean-up-tutti.md) |

Not proposed, because Tutti has it: parallel jobs with a context of their own, live output of each job, stopping work, tasks from issues ([203](203-parallel-issue-workflows.md)), independent reviews ([204](204-reviewed-issue-workflows.md)), published files ([179](179-job-artifacts.md)) and long unattended runs ([291](291-epic-unattended-workflows.md)).

Also not proposed:

- Limiting an agent's tools. The critical rule in `AGENTS.md` forbids it, so 333 checks the result instead.
- Worker roles as files in a repository. Templates and nested workflows already hold them, and agents read their own files in a checkout.
- Commands such as `/boost`. They belong to one agent.

## Slices, in suggested order

- [x] [333 — Fail a review job that changed the code](333-review-jobs-change-nothing.md) — 2 days
- [x] [334 — Let a command decide whether a step passed](334-command-checks.md) — 3 days
- [x] [335 — Send a message to a running job](335-message-a-running-job.md) — 3 days
- [x] [336 — Repeat a schedule every month](336-monthly-schedules.md) — 2 days
- [x] [337 — Share a workflow that removes outdated code](337-code-cleanup-workflow.md) — 3 days
- [x] [338 — Improve a template from its runs](338-improve-template-from-run.md) — 3 days
- [ ] [339 — Clean up Tutti with its own workflow](339-clean-up-tutti.md) — 2 days

## Done when

All slices are complete, the journeys are updated, and [339](339-clean-up-tutti.md) records a cleanup of this repository.

## Notes

333 to 336 can be worked in parallel. 337 needs 333 and 334, 339 needs 337, and 338 can be done at any time.

The video is a product demo on a small sample project. It shows no failed run and no figures for a real codebase, so what a cleanup saves is not known before 339.
