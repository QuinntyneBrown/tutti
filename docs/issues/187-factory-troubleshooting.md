# 187 — Troubleshoot and self-heal a Tutti factory

**Status:** Completed · **Type:** Epic · **Journey:** J17 · **Effort:** 31 days

## Goal

Explain why connected computers fail to share work, recover safe transient failures automatically and prove recovery with real jobs on every selected machine.

## Requirements

- [L1-029](../specs/L1.md#l1-029-factory-diagnosis-and-recovery) and [L2-101 through L2-112](../specs/L2.md#l2-101-explain-why-a-computer-cannot-take-work)

- [L2-054](../specs/L2.md#l2-054-health-and-metrics) — Health and metrics
- [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) — Say plainly when no computer can take a job
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

[Health and metrics](../detailed-designs/observability/health-and-metrics/README.md). [Factory recovery](../detailed-designs/observability/factory-recovery/README.md) and [owner checks](../detailed-designs/observability/owner-checks/README.md) cover the cross-node protocol and controls.

## Child issues

- [x] [188 — Explain why a computer cannot take work](188-factory-diagnostics.md)
- [x] [189 — Diagnose one-way discovery and blocked replies](189-mesh-path-check.md)
- [x] [190 — Restore discovery after Wi-Fi changes](190-mesh-recovery.md)
- [x] [191 — Resume stalled ledger transfers](191-sync-recovery.md)
- [x] [192 — Find native Codex under the Tutti service account](192-codex-discovery.md)
- [x] [193 — Detect expired agent sign-in before claiming work](193-agent-readiness.md)
- [x] [194 — Enforce Codex-only execution across workflows](194-codex-only-workflows.md)
- [x] [195 — Check workflow readiness before dispatch](195-workflow-preflight.md)
- [x] [196 — Guide owners through verified repairs](196-recovery-console.md)
- [x] [197 — Export a redacted troubleshooting timeline](197-recovery-audit.md)
- [x] [198 — Verify real work across three computers](198-three-node-canary.md)
- [x] [199 — Require evidence before reporting a verification job passed](199-verification-evidence.md)

## Notes

During the Mesh To Do run, a Mac served sync requests while showing zero peers. After [186](186-reciprocal-presence.md), visibility recovered. A paused laptop, missing native Codex resolution and an alternative CLI waiting for authentication still prevented useful work. Reproduce these as separate failures. A healthy network alone does not prove a usable worker.

The [physical run](198-three-node-canary.md#physical-verification) passed on one Mac and two Windows computers. See [200](200-paused-direct-worker.md) for the post-deployment follow-up. Keep local consent, privacy and agent restrictions intact throughout recovery. Effort is the sum of the child slices.
