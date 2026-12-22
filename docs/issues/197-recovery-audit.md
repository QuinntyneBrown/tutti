# 197 — Export a redacted troubleshooting timeline

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 2 days

## Goal

Let an owner share evidence across computers without sharing secrets or job content.

## Requirements

- [L2-110](../specs/L2.md#l2-110-export-a-redacted-troubleshooting-timeline) — Export a redacted troubleshooting timeline
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local
- [L2-053](../specs/L2.md#l2-053-structured-logs-and-job-audit) — Structured logs and job audit
- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health and metrics

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/observability/logging/README.md)

## Acceptance criteria

1. Correlate relative times, node aliases, versions, reason codes, job transitions, retry counts and before/after repair evidence. Cap history by age and size.
2. Allowlist fields before serialization. Exclude raw logs, arguments, user paths, prompts, outputs, tokens, OAuth links, join codes and private keys. Restrict export to the local owner.
3. Seed sensitive fixtures and verify absence in logs and export. Test unavailable peers, partial records, clock skew and retention expiry.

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
