# 237 — Define bidirectional CCSDS packets over UDP

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Receivers can identify and decode packets from every node.

## Requirements

- [L2-237](../specs/L2.md#l2-237-define-bidirectional-ccsds-packets-over-udp)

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

Use CCSDS Space Packet Protocol for telemetry and telecommands. Define APIDs, packet types, sequence counts, lengths, timestamps, node identity, schema version, byte order and field layouts. Configure destinations and listening ports. Bound datagrams to the configured path MTU. Reject malformed, truncated, unsupported or misaddressed packets before dispatch.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)
