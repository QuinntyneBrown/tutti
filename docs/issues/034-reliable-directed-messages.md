# 034 — Reliable directed messages

**Status:** Open · **Type:** Slice · **Journey:** J03 · **Effort:** 3 days

Epic: [028 — Mesh protocol](028-epic-mesh-protocol.md)

## Goal

Directed messages are delivered once despite loss, with acks and retries at 200, 400, 800 and 1600 ms, and fail with `PeerUnreachable` in no more than 3.5 s.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-011 — Reliable directed messages (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/mesh/reliable-messages/README.md`

## Depends on

- [030 — Replay protection and hybrid logical clock](030-replay-protection-and-hlc.md)

## Scope

- `Ack`, retry scheduler on `TimeProvider`, receiver deduplication by sender and sequence.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-011 AC1-AC3 with scripted loss.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
