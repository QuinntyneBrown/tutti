# 377 — Install the global tutti tool and report watcher status

**Status:** Completed · **Type:** Slice · **Journey:** J22 · **Effort:** 2 days

## Goal

Run tutti update-status from any folder on Windows and Mac to verify the version watcher.

## Requirements

- [L2-321](../specs/L2.md#l2-321-global-tool-and-watcher-status) — Global tool and watcher status

## Design

- [Detailed design](../detailed-designs/cli/global-tool/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed N/A — terminal output only
- [x] 4. HTML mocks match the design N/A — terminal output only
- [x] 5. Design system updated N/A — terminal output only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Keep the scheduler independent of the tool it updates.
