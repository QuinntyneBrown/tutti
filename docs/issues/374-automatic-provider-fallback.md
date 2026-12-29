# 374 — Verify automatic provider fallback on the local node

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 0.5 day

## Goal

Prefer Claude locally. Verify that agy finishes the same job after a real usage limit and takes subsequent work directly.

## Requirements

- [L2-271](../specs/L2.md#l2-271-usage-limits-and-sign-in) — Usage limits and sign-in

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md)
- [Live findings and reproduction](../automatic-provider-fallback.md)

## Definition of done

- [x] 1–6. N/A per the [definition of done](../definition-of-done.md). Operational verification and documentation only. No software, UI or journey changes.
- [x] 7. Verify both jobs, timing, retry budget and provider priority. Run the existing acceptance and pre-push checks.
- [x] 8. Publish the findings to main.

## Notes

The local setting and preference label were changed together in the final configuration. Codex remains available in third place.
