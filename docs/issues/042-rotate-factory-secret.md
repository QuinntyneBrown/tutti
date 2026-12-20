# 042 — Rotate the factory secret

**Status:** Completed · **Type:** Slice · **Journey:** J04 · **Effort:** 3.5 days

Epic: [037 — Factory membership](037-epic-factory-membership.md)

## Goal

Any member issues a new secret that reaches every online member within 5 s; the old key stops working after 60 s, and a member that missed it is told to rejoin.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-007](../specs/L2.md#l2-007-rotate-the-factory-secret) — Rotate the factory secret (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/factory/rotate-secret/README.md`

## Depends on

- [039 — Join codes and joining a factory](039-join-codes-and-joining.md)
- [034 — Reliable directed messages](034-reliable-directed-messages.md)

## Scope

- Rotation message sent with the old key over reliable directed messages; key epochs with a 60 s grace period.
- "Factory secret changed" state on the stale node.

## Out of scope

- Settings drawer button (slice 052) and banner (slice 067) reuse this API.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-007 AC1-AC3.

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

- Key ring in `EnvelopeCodec` (keys chosen by header factory ID; accepted keys expire into retired ones, which open as `stale-key`), `SecretRotationService`, `SecretRotation` (14) and `KeyRetired` (15) messages, `CurrentFactory.Rotate` (presence keeps its session), `factory_membership` columns for the previous key, epoch and `secret_changed`.
- Rotation gives the factory a new ID, because the ID is derived from the secret (L2-004).
- Concurrent rotations settle on the larger (epoch, new factory ID); covered by a test.
- Process note: the acceptance tests for this slice were written before the implementation but were first run after it, so they were not seen failing first.
- Done out of the STREAMS.md order (before 041), because 041's requeue check on peers needs ledger replication (044, stream D).
