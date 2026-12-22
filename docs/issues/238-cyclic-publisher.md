# 238 — Publish every state message at 20 Hz

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Operators receive a coherent snapshot every 50 ms from each running node.

## Requirements

- [L2-238](../specs/L2.md#l2-238-publish-every-state-message-at-20-hz)

## Design

- [Observe and command](../detailed-designs/telemetry/observe-and-command/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI changes
- [x] 4. HTML mocks match the design (UI) — N/A, no UI changes
- [x] 5. Design system updated (UI) — N/A, no UI changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The acceptance host isolates the background Wi-Fi sampler from agent and Git process recordings. This preserves the process assertions after 086.

Publish every cyclic group on every tick, including idle state. Twenty groups imply 400 packets per second per node when each fits one datagram. Use a monotonic schedule, shared cycle ID, capture time and freshness indicators. Cache slower measurements. Count missed ticks, dropped packets and send errors. Avoid catch-up bursts and blocking job execution.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)
