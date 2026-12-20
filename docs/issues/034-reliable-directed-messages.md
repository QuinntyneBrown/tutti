# 034 — Reliable directed messages

**Status:** Completed · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

Directed messages are delivered once despite loss, with acks and retries at 200, 400, 800 and 1600 ms, and fail with `PeerUnreachable` in no more than 3.5 s.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-014](../specs/L2.md#l2-014-reliable-directed-messages) — Reliable directed messages (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/reliable-messages/README.md`

## Depends on

- [030 — Replay protection and hybrid logical clock](030-replay-protection-and-hlc.md)

## Scope

- `Ack`, retry scheduler on `TimeProvider`, receiver deduplication by sender and sequence.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-014 AC1-AC3 with scripted loss.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Each attempt is a fresh envelope carrying a stable message ID, so replay protection (030) never drops a retry; the receiver deduplicates by sender and message ID.
- After the fifth attempt the sender waits 400 ms more: `PeerUnreachable` comes at 3.4 s.
- Later slices send through `MeshSession.Current.Messenger` and subscribe to its `Received` event.
