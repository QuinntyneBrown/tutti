# 240 — Report current work, timing and results

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Operators can see what a node is doing and how long each attempt took.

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

Group queue, current job, workflow, agent, progress, timing, results and command state alongside the machine groups. Include job and attempt IDs, repository, stage, active task, queue delay, elapsed time, retries, final duration, outcome, exit code, artifact references and totals. Preserve the last result while idle. Cover hundreds of distinct fields across both slices.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)
