# 378 — Use a supported Codex Fast model and stop futile local retries

**Status:** Completed · **Type:** Bug · **Journey:** J14 · **Effort:** 0.5 days

## Goal

Use GPT-6 Luna (`gpt-6-luna`) for Fast unless overridden. Let the owner correct an unsupported model immediately when a workflow requires local Codex.

## Requirements

- [L2-311 AC1](../specs/L2.md#l2-311-model-tiers-and-provider-defaults) and [profile design](../detailed-designs/agents/agent-profiles/README.md)

- [L2-270 AC7](../specs/L2.md#l2-270-automatic-retries)

## Design

- [Retry decisions](../detailed-designs/lifecycle/retry/README.md)

## Definition of done

- [x] 1. Update L1-008, L1-032, L2-311 and L2-270
- [x] 2. Update J14
- [x] 3–5. N/A. No visual or interaction changes. The existing settings mock reflects the new default.
- [x] 6. Update retry design and sequence
- [x] 7. Run acceptance tests from red to green and npm test
- [x] 8. Close requirements and journey and publish to main

## Notes

Relay Tally's local Fast workflow selected Luna and queued a retry despite an explicit account incompatibility. Keep other machines eligible when placement is open.
