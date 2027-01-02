# 547 — Delete a job's folder whatever it holds

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

Finished jobs never leave folders that can't be deleted, so they don't fill the disk or get in the way of a later attempt.

## Requirements

- [L2-354](../specs/L2.md#l2-354-delete-whatever-a-job-left-in-its-folder) — Delete whatever a job left in its folder

## Design

- [Deleting a folder](../detailed-designs/agents/job-workspace/README.md#deleting-a-folder)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L1-008 already covers it)
- [x] 2. Journeys updated at start
- [x] 3. N/A (worker only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (worker only) — HTML mocks match the design (UI)
- [x] 5. N/A (worker only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Found in the log of a live worker. Clean-up of job aa37f9f5 failed every 15 minutes, 390 times in the four newest daily logs, and would never have succeeded. The agent had made a file whose name ends in a dot, and Windows drops that dot from an ordinary path.

The same code had three more gaps: it followed links out of the folder and around loops, it left read-only folders locked, and on Linux and macOS it unlocked only the first level. Tutti also uses this code for a job's input folders, so a later attempt could be affected too.

Five of the six new tests failed first. The sixth, for a file in use, passed before and guards what already worked. The Linux and macOS branches were not run on those systems.

On Windows, 47 of 85 worker, checkout and publication acceptance tests fail, the same ones with and without this change. So do the two cases of `WorkflowFailureResilienceTests.Capture_inputs_survive_repair_and_resume`. `npm test` doesn't select them.
