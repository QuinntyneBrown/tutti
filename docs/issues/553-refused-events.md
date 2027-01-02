# 553 — Recover past an event that can't be accepted

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

One event that a computer can't accept no longer keeps other jobs and results of a peer from it.

## Requirements

- [L2-360](../specs/L2.md#l2-360-recover-past-an-event-that-cant-be-accepted) — Recover past an event that can't be accepted

## Design

- [Refused events](../detailed-designs/ledger/anti-entropy/README.md#refused-events-553-l2-360)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L1-005 already covers it)
- [x] 2. Journeys updated at start
- [x] 3. N/A (replication only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (replication only) — HTML mocks match the design (UI)
- [x] 5. N/A (replication only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

On 29 and 30 December 2026 this computer refused 18 events of a peer again and again for over three hours, because its version didn't know the property `inputsFrom`. [413](413-workflow-input-replication.md) taught it that property. This issue covers every other event that a version may not know.

The logs show that the events were sent again and again. They don't show whether events behind them were lost that day. The test reproduces that with more than 10,000 later events. An active job writes a heartbeat every 5 s, so a busy computer reaches that number in less than a day.

Computers that run an older version keep the old behaviour until they update.
