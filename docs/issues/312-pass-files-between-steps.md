# 312 — Give a step the files published by earlier steps

**Status:** Open · **Type:** Slice · **Journey:** J25 · **Effort:** 2 days

## Goal

A step can work on the files an earlier step published, on whichever computer it runs.

## Requirements

- To be added (L2-NNN)
- [L2-096](../specs/L2.md#l2-096-publish-and-retain-job-artifacts) — Publish and retain job artifacts
- [L2-097](../specs/L2.md#l2-097-download-artifacts-from-a-job-or-workflow-run) — Download artifacts from a job or workflow run
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md) — to be updated

## Acceptance criteria

1. A dependency can include files. The owner chooses this per link and it is off by default.
2. Before the agent starts, the chosen files are in a read-only input folder outside the Git checkout, grouped by the step that made them, and the agent is told where they are.
3. Files from another computer are fetched and checked against their digest. If the producer is unavailable, the step waits and retries within a bound, then fails with a reason that names the step.
4. Same-name files from different steps stay separate. Retries and resumed runs get the same files.
5. The choice survives saving, copying, upload, download and nesting of workflows.
6. Local-only work never sends its files to a peer.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).

What the code does today, read at `034f8a29` (0.1.235):

- `JobWorker` gives a job its dependencies' results as text in the preamble. `TUTTI_ARTIFACTS_DIR` is only for publishing.
- A job can publish up to 32 files, 16 MiB each and 32 MiB together. Larger files belong in [313](313-local-folders-for-jobs.md).
