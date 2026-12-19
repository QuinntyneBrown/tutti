# 049 — Capability matching and eligibility

**Status:** Open · **Type:** Slice · **Journey:** J08 · **Effort:** 2.5 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Only nodes that accept, have a free slot, have every required capability and a usable agent can take a job, and jobs no online node can run say why.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-019 — Capability matching (AC1-AC2)
- L2-034 — New job dialog (AC4)

## Design

- Detailed design to write: `docs/detailed-designs/scheduling/eligibility/README.md`

## Depends on

- [047 — Node settings API and capabilities](047-node-settings-and-capabilities.md)

## Scope

- Eligibility function shared by scheduler and UI.
- "No online node can run this job" warning after 10 s; New job dialog warning per capability.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-019 AC1-AC2; L2-034 AC4.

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
