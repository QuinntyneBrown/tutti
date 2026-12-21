# 186 — Discover peers when multicast works in one direction

**Status:** Completed · **Type:** Bug · **Journey:** J13 · **Effort:** 1 day

## Goal

Both computers show each other online even if only one receives group announcements.

## Requirements

- [L2-008](../specs/L2.md) — Reciprocal presence

## Design

- [Detailed design](../detailed-designs/mesh/presence/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The Mac received authenticated sync requests but listed zero peers. Steps 3–5 are N/A because the existing peer states and screens are unchanged.

The simulated one-way link first returned no peer at five seconds. After the fix both nodes stayed online, expired after both group paths stopped, and stopped direct replies after multicast recovered. All suites passed. The node receiving group announcements needs the update to send replies.
