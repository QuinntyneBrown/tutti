# 238 — Publish every state message at 20 Hz

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Operators receive a coherent snapshot every 50 ms from each running node.

## Requirements

- To be added (L2-NNN)

## Design

- To be written.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — N/A, no UI changes
- [ ] 4. HTML mocks match the design (UI) — N/A, no UI changes
- [ ] 5. Design system updated (UI) — N/A, no UI changes
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Publish every cyclic group on every tick, including idle state. Twenty groups imply 400 packets per second per node when each fits one datagram. Use a monotonic schedule, shared cycle ID, capture time and freshness indicators. Cache slower measurements. Count missed ticks, dropped packets and send errors. Avoid catch-up bursts and blocking job execution.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)
