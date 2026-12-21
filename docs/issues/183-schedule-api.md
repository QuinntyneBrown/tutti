# 183 — Schedule one-time and recurring work through the owner API

**Status:** Completed · **Type:** Slice · **Journey:** J26 · **Effort:** 3 days

## Goal

Let owners schedule a standalone job or full workflow, inspect upcoming work and stop future launches even after restarting Tutti.

## Requirements

- [L2-099](../specs/L2.md#l2-099-scheduled-launches) — Scheduled launches

## Design

[Schedule work](../detailed-designs/scheduling/schedule-work/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, owner API only
- [x] 4. HTML mocks match the design (UI) — N/A, owner API only
- [x] 5. Design system updated (UI) — N/A, owner API only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [182](182-scheduled-work.md). Keep existing immediate workflow loops working.
