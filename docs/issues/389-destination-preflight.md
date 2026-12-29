# 389 — Check job destinations before external changes

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Distinguish named folder access from a path in the task. Identify missing write access before publishing partial work.

## Requirements

- [L2-288 AC8](../specs/L2.md#l2-288-local-folders-for-jobs)

## Design

- [Detailed design](../detailed-designs/agents/job-access/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A. No screens, controls or styles change.
- [x] 4. HTML mocks match the design — N/A. No screens, controls or styles change.
- [x] 5. Design system updated — N/A. No screens, controls or styles change.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Jobs 214e7407 and 121b7f80 required external destinations. One reported a remote change before discovering the checkout conflict. Do not grant access or treat an artifact as successful delivery to a required path.
