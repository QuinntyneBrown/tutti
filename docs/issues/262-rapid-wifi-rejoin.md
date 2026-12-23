# 262 — Rejoin once after rapid Wi-Fi changes

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 0.5 days

## Goal

Keep peers on the final endpoint when Wi-Fi changes several times in quick succession.

## Requirements

- [L2-044](../specs/L2.md) — AC3, rapid address changes

## Design

- [Detailed design](../detailed-designs/resilience/network-changes/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A, backend only)
- [x] 4. HTML mocks match the design (N/A, backend only)
- [x] 5. Design system updated (N/A, backend only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

A fixed wait from the first notification can rebind to an intermediate address while Wi-Fi is still changing.

The monitor now measures the 500 ms quiet period from the latest notification, carrying wake events across waits. A 4 s cap leaves room to announce within the existing 5 s target.

The two-node simulation raised three address changes 350 ms apart. Before the fix the transport had already switched to the second address 450 ms after the third change. The regression checks that the original binding survives that interval, the peer learns the final endpoint and only one rejoin is logged. A second simulation keeps notifications coming every 400 ms after wake to check the cap.
