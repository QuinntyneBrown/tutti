# 239 — Report node health, resources and connected networks

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Operators can identify saturated machines and disconnected peers.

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

Cover node identity, lifecycle, readiness, process, CPU, memory, runtime and GC, disk, interfaces, network membership, peer links and transport. Include uptime, versions, blockers, utilization, available bytes, I/O rates, addresses, link state, throughput, latency, loss and last contact. Identify each interface and network. Distinguish missing values from zero. Exclude secrets.

Parent epic · [236 — Observe and command Tutti nodes over UDP](236-epic-node-telemetry.md)
