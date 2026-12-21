# 167 — Repeat work on a natural-language interval

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

Epic [164 — Workflows](164-epic-workflows.md)

## Goal

Add a loop card with a prompt and an interval. Show the browser’s interpretation before starting, and let the owner stop future runs.

## Requirements

- To be added (L2-092)

## Design

- To be written

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Prefer the on-device Prompt API. Never schedule an unresolved interval. Depends on [165](165-visual-workflows.md).
