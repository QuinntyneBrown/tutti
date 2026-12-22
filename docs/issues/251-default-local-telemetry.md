# 251 — Publish telemetry and listen for commands by default

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 1 day

## Goal

Start both UDP directions with the node, even if no monitoring client is running. Keep command authorization explicit.

## Requirements

- [L2-237 AC3–4](../specs/L2.md#l2-237-define-bidirectional-ccsds-packets-over-udp)

## Design

- [Observe and command](../detailed-designs/telemetry/observe-and-command/README.md#define-bidirectional-ccsds-packets-over-udp)

## Definition of done

- [x] 1. Update L1 and L2.
- [x] 2. Update J17.
- [x] 3–5. Magic Patterns, mocks and design system are N/A because no screen changes.
- [x] 6. Document the transport defaults.
- [x] 7. Reproduce the missing defaults and verify both directions.
- [x] 8. Update status and publish to main.

## Evidence

The production host returned no endpoints and treated `off` as a literal address before the fix. All 20 focused checks then passed. A loopback test starts without a receiver, attaches one later, and checks that an unknown operator receives an Unauthorized reply. The signed node command tests verify execution with explicit grants.
