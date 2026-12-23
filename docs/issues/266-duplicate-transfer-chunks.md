# 266 — Handle duplicate and out-of-order transfer chunks

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 0.5 day

## Goal

Recover a missing chunk on time even when later chunks arrive repeatedly.

## Requirements

- [L2-015 AC5](../specs/L2.md#l2-015-chunked-payload-transfer) — Gap recovery

## Design

- [Detailed design](../detailed-designs/mesh/chunked-transfer/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Steps 3–5 are N/A because only mesh reception changes.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Repeated copies of a stored index reset the gap timer and can delay recovery until timeout. Only advance the timer when a valid chunk fills an empty slot.

Before the fix, the acceptance test timed out waiting for a Nack at 200 ms of
simulated time. After the fix, all seven chunked transfer tests passed. The
new case delivers indexes 2, 0, 2, checks that only index 1 is requested,
then supplies 1 and another 2. It verifies one byte-exact delivery and no
remaining buffer. The 200 ms gap interval and 30 s deadline stay unchanged.
