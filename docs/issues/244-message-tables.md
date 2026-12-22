# 244 — Document telemetry and commands in two simple tables

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Operators can look up any field or command argument in docs/.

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

Create docs/telemetry.md with Message name, Data point name, Description. Include every cyclic and event field. Create docs/commands.md with Command name, Parameter, Description. Repeat names on each row. Use one row per field or parameter and an em dash for parameterless commands. Limit each description to 12 words. Include units where applicable. Keep wire details in the design.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)
