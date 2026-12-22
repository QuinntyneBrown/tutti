# 188 — Explain why a computer cannot take work

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Give the owner a read-only diagnostic snapshot per computer and per waiting job.

## Requirements

- [L2-101](../specs/L2.md#l2-101-explain-why-a-computer-cannot-take-work) — Explain why a computer cannot take work
- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health and metrics
- [L2-053](../specs/L2.md#l2-053-structured-logs-and-job-audit) — Structured logs and job audit
- [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) — Say plainly when no computer can take a job

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/observability/health-and-metrics/README.md)

## Acceptance criteria

1. Separate membership, last authenticated presence, directional reachability, sync progress, agent readiness, consent, free slots, capabilities and job dependencies. Give each a timestamp and reason code.
2. Report unknown when the peer is silent or too old to supply evidence. An empty peer list must not prove that a factory has only one member.
3. Cover healthy, offline, stale, paused, busy and capability mismatch fixtures. A snapshot must never start an agent job or change settings.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 4. HTML mocks match the design (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 5. Design system updated (UI) — N/A, backend only. The owner interface is tracked separately.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [187 — Troubleshoot and self-heal a Tutti factory](187-factory-troubleshooting.md).

Dependencies — None.
