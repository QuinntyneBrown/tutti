# 480 — Require delivery of authorized work

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 0.25 days

## Goal

Prevent workflow authors from adding restrictions that leave requested implementation unpublished.

## Requirements

- [L2-113](../specs/L2.md) — GitHub checkpoints

## Design

[ADR-0003](../adr/general/0003-authorized-delivery.md)

## Definition of done

- [x] 1–2. Existing publication behavior retained. No new software requirement or journey.
- [x] 3–5. N/A for operating instructions without UI changes.
- [x] 6. Record the decision in the ADR and AGENTS.md.
- [x] 7. Check the decision against the existing publication mechanism and run npm test. No runtime behavior changed.
- [x] 8. Update the issue index and publish to main.

## Notes

The implementation workflow in the target repository owns its publication configuration.
