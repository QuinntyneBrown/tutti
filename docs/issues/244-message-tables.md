# 244 — Document telemetry and commands in two simple tables

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Operators can look up any field or command argument in docs/.

## Requirements

- [L2-244 — Document telemetry and commands in two simple tables](../specs/L2.md#l2-244-document-telemetry-and-commands-in-two-simple-tables)

## Design

- [Observe and command](../detailed-designs/telemetry/observe-and-command/README.md#document-telemetry-and-commands-in-two-simple-tables) · [Telemetry table](../telemetry.md) · [Commands table](../commands.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, documentation tables only
- [x] 4. HTML mocks match the design (UI) — N/A, documentation tables only
- [x] 5. Design system updated (UI) — N/A, documentation tables only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing (`TelemetryDocsTests`, telemetry/command suite and `Tutti.Node.Tests` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Create docs/telemetry.md with Message name, Data point name, Description. Include every cyclic and event field. Create docs/commands.md with Command name, Parameter, Description. Repeat names on each row. Use one row per field or parameter and an em dash for parameterless commands. Limit each description to 12 words. Include units where applicable. Keep wire details in the design.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)
