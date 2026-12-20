# 047 — Node settings API and capabilities

**Status:** Open · **Claimed by:** stream B · **Type:** Slice · **Journey:** J05 · **Effort:** 3 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

The owner sets the node name, slots, accepting state, accepted kinds and labels, and the node advertises generated capabilities (OS, agents, tools, labels) in its announcements.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-024](../specs/L2.md#l2-024-node-accepting-controls) — Node accepting controls (AC1-AC4)
- [L2-022](../specs/L2.md#l2-022-capability-matching) — Capability matching (AC3)

## Design

- Detailed design to write: `docs/detailed-designs/scheduling/node-settings/README.md`

## Depends on

- [014 — Agent profiles and CLI probe](014-agent-profiles-and-probe.md)
- [032 — Presence announcements and peer liveness](032-presence-and-liveness.md)

## Scope

- `GET/PUT /api/node/settings` with validation.
- Capability generator: `os:*`, `agent:*`, `tool:git`, `label:*`.

## Out of scope

- Settings drawer UI (slice 052).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-024 AC1, AC4 (AC2-AC3 re-run in slice 050).
- L2-022 AC3.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
