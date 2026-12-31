# 488 — Allow Software Development checkouts in the job workspace

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Start and continue Software Development without granting access to a personal projects directory.

## Requirements

- [L2-113 AC12](../specs/L2.md) — Workspace checkout

## Design

- [Detailed design](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A, workflow instructions only)
- [x] 4. HTML mocks match the design (N/A, workflow instructions only)
- [x] 5. Design system updated (N/A, workflow instructions only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Sento stopped before repository creation on a Windows worker. All twelve cards required an external checkout even though the job supplied no writable folder. Preserve the worker access rules and saved run definitions.

The acceptance test failed on the old checkout instructions and passed with the updated policy across all twelve resolved jobs. The focused suite also covers bundle refresh and policy inheritance. Start a fresh run from the updated template for Sento.
