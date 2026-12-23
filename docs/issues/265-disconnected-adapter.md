# 265 — Drop a disconnected pinned adapter

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 0.5 day

## Goal

When a pinned adapter disconnects, stop reporting its stale address as connected. Keep the local API available and respect the pin until the adapter returns.

## Requirements

- [L2-010 AC4](../specs/L2.md#l2-010-network-interface-selection) — Pinned adapter availability

## Design

- [Detailed design](../detailed-designs/mesh/udp-transport/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Steps 3–5 are N/A because the selector reuses existing health states and changes no UI.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The OS can retain an adapter's name and IPv4 address after the link goes down.
Check link state on each selection. Exercise loss, removal and return with a
second live adapter present. Verify degraded health through the local API.

Before the fix, the stale-address acceptance test received `connected` instead of
`interface-not-found`. After the link-state check, all 11 interface selection
and network change tests passed. The ping endpoint stayed available and
reselection used only the returning adapter's new address. Timeouts are unchanged.

After integrating issue 263 the wake test timed out waiting for a requeue.
Only that test opts into the previous 20-second lease so it still exercises
recovery after expiry. Production defaults and test deadlines stay unchanged.
