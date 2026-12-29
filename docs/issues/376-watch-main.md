# 376 — Watch origin/main and force local upgrades

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 2 days

## Goal

Automatically deploy new commits on the signed-in computer even while jobs run.

## Requirements

- [L2-320](../specs/L2.md#l2-320-watch-originmain) — Watch origin/main

## Design

- [Detailed design](../detailed-designs/cli/watch-main/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed N/A — background service only
- [x] 4. HTML mocks match the design N/A — background service only
- [x] 5. Design system updated N/A — background service only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Keep local changes intact. Reuse forced installer restarts and job recovery.
