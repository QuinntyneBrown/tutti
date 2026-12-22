# 204 — Review generated changes and retry rejected work

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Require evidence, review each change independently and retry rejected work without restarting a long run. Verify the integrated result in a fresh checkout before declaring success.

## Requirements

- [L2-093 — Jobs from workflow tasks](../specs/L2.md#l2-093-jobs-from-workflow-tasks)

## Design

- [Detailed design](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A — existing generator controls and job views are unchanged.
- [x] 4. HTML mocks match the design (UI) — N/A — existing generator controls and job views are unchanged.
- [x] 5. Design system updated (UI) — N/A — existing generator controls and job views are unchanged.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Use the existing task review, artifact download and job detail views. Inspect every attempt in the run history. Choose an explicit opt-in so ordinary jobs and existing saved generators retain their behavior.

## Verification

The workflow suite ran 111 implementations and 111 reviews across two simulated restarts, then released a single integrated verification. Additional tests cover mismatched artifact bytes, review against a different commit, rejection and correction, bounded retries, cancellation, return to review on an integrated failure, and recent-run counts. The full test command passed. Thirteen opt-in integration tests were skipped.
