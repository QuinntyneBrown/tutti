# 264 — Retry after a lost acknowledgement and intervening traffic

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 0.5 days

## Goal

If an acknowledgement is lost and a newer request arrives before the retry, the peer must process each request once and acknowledge the retry.

## Requirements

- [L2-014](../specs/L2.md) — AC4, interleaved directed messages

## Design

- [Detailed design](../detailed-designs/mesh/reliable-messages/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (N/A, backend test only)
- [x] 4. HTML mocks match the design (N/A, backend test only)
- [x] 5. Design system updated (N/A, backend test only)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The existing single-request test leaves the original ID as the most recent one. A receiver remembering only the last ID could pass that test and repeat the first action after handling a second request.

The new acceptance test drops the first Ack, completes a second send and advances fake time by 200 ms. It waits for the receiver to finish handling each copy. Both sends must succeed, the retry must keep its message ID in a fresh envelope, and the application must receive exactly the two original requests.

The existing messenger passed. Temporarily using envelope sequence for duplicate detection caused the delivery assertion to fail with a third callback. Restoring message ID detection passed all five ReliableMessagesTests. Production code and retry timeouts are unchanged.
