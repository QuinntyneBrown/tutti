# 076 — Structured logs and job audit

**Status:** Open · **Type:** Slice · **Journey:** J17 · **Effort:** 2.5 days

Epic: [075 — Observability, performance and accessibility](075-epic-quality-and-observability.md)

## Goal

The node writes rolling JSON logs with node, job and peer IDs, so one job's whole story can be found by its ID.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-050 — Structured logs and job audit (AC1)

## Design

- Detailed design to write: `docs/detailed-designs/observability/logging/README.md`

## Depends on

- [050 — Claim protocol](050-claim-protocol.md)

## Scope

- JSON console and file sinks, daily roll, 14-day retention, redaction enricher from slice 017.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-050 AC1.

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
