# 250 — Exchange node packets with the generated Station package

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Use the same generated CCSDS framing on the station and the node for state, events, commands and replies.

## Requirements

- [L2-250](../specs/L2.md#l2-250-generated-station-packets)

## Design

- [Detailed design](../detailed-designs/telemetry/observe-and-command/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — backend only. Magic Patterns design confirmed (UI)
- [x] 4. N/A — backend only. HTML mocks match the design (UI)
- [x] 5. N/A — backend only. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The [Station generator](https://github.com/QuinntyneBrown/tutti-protocol) provides envelope support for APIDs 1–21 alongside the typed command and response.
