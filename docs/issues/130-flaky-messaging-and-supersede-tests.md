# 130 — Steady the reliable-message and supersede acceptance tests

**Status:** Completed · **Type:** Slice · **Journey:** N/A · **Effort:** 0.5 day

## Goal

`npm test` passes reliably. `ReliableMessagesTests` and `SupersedeDuplicatesTests` fail now and then when the whole .NET suite runs, and pass when run alone.

## Requirements

- No requirement changes; reliable messages (L2-014) and superseding duplicates (L2-021) are already specified.

## Design

- No design change; the fixes are in the tests, as in [084](084-flaky-ledger-replication-tests.md).

## Depends on

- [084 — Steady the ledger replication acceptance tests](084-flaky-ledger-replication-tests.md)

## Scope

- `ReliableMessagesTests`: wait for the receiver's handler, and let real work settle before each clock step.
- `SupersedeDuplicatesTests`: keep the two posts concurrent, and drive the replication step settled.

## Out of scope

- The other tests that copy the unsettled `Drive` (084 lists them); they can adopt the same fix if they flake.

## Acceptance tests

- Both classes pass 80 of 80 runs, 8 at a time in parallel, under 8 busy CPU loops.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — N/A, no real race in the product
- [x] 2. Journeys updated at start — N/A
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI
- [x] 4. HTML mocks match the design (UI) — N/A, no UI
- [x] 5. Design system updated (UI) — N/A, no UI
- [x] 6. Detailed design written — N/A, the fix is in the tests, not the product
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — reproduced under load (1 of 16, then 5 of 24 parallel runs failed), then 0 of 80
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-20, macOS: while finishing 104, full `npm test` runs failed once each on `ReliableMessagesTests.A_message_whose_first_two_copies_are_lost_is_delivered_once` and `SupersedeDuplicatesTests.The_later_of_two_concurrent_duplicates_is_superseded_and_only_one_runs`, then passed.
- Causes, all in the tests:
  - `ReliableMessenger` acknowledges a copy before its handlers run, so the sender's `Delivered` can come a moment before the receiver's handler records the message; the test asserted on it at once ("The collection was empty"). It now waits, in real time, for the one message.
  - `ReliableMessagesTests.Drive` moved the clock 100 ms every real millisecond, so a stall on a loaded machine read as lost Acks: the retry landed outside 0.6–1.4 s, or the last send ran out its 3.5 s ladder. It now waits, for at most 50 ms, until every inbox is drained and nothing new has arrived for two polls (`SimulatedNetwork.InboxesEmpty`); idle steps cost a few milliseconds, so the L2-014 AC3 budget of one real second holds.
  - `SupersedeDuplicatesTests` assumed no job reaches the other node until the clock moves, but replication needs no node time: under load one post was deduplicated against the other's job, and both posts returned the same id. A 40 ms simulated latency during the two posts, inside the 300 ms claim window, keeps them concurrent; the step that waits for both jobs on both nodes uses a settled drive, as 084's `DriveSettled` does.
