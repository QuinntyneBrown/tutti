# 193 — Detect expired agent sign-in before claiming work

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 2 days

## Goal

Keep an installed but signed-out CLI from repeatedly taking jobs it cannot run.

## Requirements

- [L2-106](../specs/L2.md#l2-106-detect-expired-agent-sign-in-before-claiming-work) — Detect expired agent sign-in before claiming work
- [L2-028](../specs/L2.md#l2-028-agent-profiles-and-cli-resolution) — Agent profiles and CLI resolution
- [L2-022](../specs/L2.md#l2-022-capability-matching) — Capability matching
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local

## Design

- [Factory recovery](../detailed-designs/observability/factory-recovery/README.md)
- [Detailed design](../detailed-designs/agents/agent-profiles/README.md)

## Acceptance criteria

1. Use bounded noninteractive readiness checks in the actual worker context. Distinguish missing, signed out, timed out, ready and unknown. Never start OAuth or submit a paid task as a probe.
2. After a confirmed authentication failure, suspend that profile, explain local sign-in and recheck on demand or with backoff. Publish recovery without changing owner consent.
3. Test a successful version check followed by a login timeout, recovery, and a provider without a status command. Never expose login URLs, codes or credentials.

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

Dependencies — [192 — Find native Codex under the Tutti service account](192-codex-discovery.md).
