# 382 — Correct Codex tier IDs and Claude Frontier

**Status:** Completed · **Type:** Bug · **Journey:** J14 · **Effort:** 0.5 days

## Goal

Make Codex jobs launch with supported Astra, Sol and Terra identifiers. Restore Claude Fable on Claude Frontier. Preserve owner overrides.

## Requirements

- [L2-311 AC1](../specs/L2.md#l2-311-model-tiers-and-provider-defaults)
- [L2-312 AC3](../specs/L2.md#l2-312-select-a-model-tier-on-a-job)

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)

## Definition of done

- [x] 1. Update L1-008 and L2-311
- [x] 2. Update J14
- [x] 3–5. N/A for layout and components. Only the values supplied by provider profiles change. Refresh the existing settings example.
- [x] 6. Document provider model IDs
- [x] 7. Run failing acceptance tests, then pass them and npm test
- [x] 8. Close requirements and journey and publish to main

## Notes

The Codex CLI rejected Sol before dispatch. All three full GPT model IDs passed individual local Codex smoke tests.
