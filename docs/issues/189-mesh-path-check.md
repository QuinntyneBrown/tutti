# 189 — Diagnose one-way discovery and blocked replies

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 2 days

## Goal

Show which direction fails when peers disagree about who is online.

## Requirements

- [L2-102](../specs/L2.md#l2-102-diagnose-one-way-discovery-and-blocked-replies) — Diagnose one-way discovery and blocked replies
- [L2-008](../specs/L2.md#l2-008-multicast-presence-announcements) — Multicast presence announcements
- [L2-009](../specs/L2.md#l2-009-peer-liveness) — Peer liveness
- [L2-014](../specs/L2.md#l2-014-reliable-directed-messages) — Reliable directed messages
- [L2-031](../specs/L2.md#l2-031-run-in-the-users-session) — Run in the user's session

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/mesh/presence/README.md)

## Acceptance criteria

1. Compare authenticated multicast receipts with direct replies, selected interfaces, advertised endpoints, clock skew and protocol compatibility. Distinguish discovery from successful delivery.
2. Identify version gaps, including peers predating 186. Give local Windows firewall and macOS interface checks without opening ports or relying on ping.
3. Simulate each missing direction, lost replies and unsupported probes. Ignore unauthenticated input and rate-limit replies per member.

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

Dependencies — [188 — Explain why a computer cannot take work](188-factory-diagnostics.md).
