# 236 — Observe and command Tutti nodes over UDP

**Status:** Completed · **Type:** Epic · **Journey:** J17 · **Effort:** 22 days

## Goal

Operators can inspect every node at 20 Hz and direct its work remotely.

## Requirements

- [L2-237](../specs/L2.md#l2-237-define-bidirectional-ccsds-packets-over-udp)
- [L2-238](../specs/L2.md#l2-238-publish-every-state-message-at-20-hz)
- [L2-242](../specs/L2.md#l2-242-accept-one-command-and-reject-concurrent-requests)
- [L2-239](../specs/L2.md#l2-239-report-node-health-resources-and-connected-networks)
- [L2-240](../specs/L2.md#l2-240-report-current-work-timing-and-results)
- [L2-241](../specs/L2.md#l2-241-emit-one-event-per-failure-occurrence)
- [L2-243](../specs/L2.md#l2-243-expose-node-operations-as-telecommands)
- [L2-244](../specs/L2.md#l2-244-document-telemetry-and-commands-in-two-simple-tables)

## Design

- [Observe and command](../detailed-designs/telemetry/observe-and-command/README.md)

## Child issues

- [x] [237 — Define bidirectional CCSDS packets over UDP](237-ccsds-udp.md)
- [x] [238 — Publish every state message at 20 Hz](238-cyclic-publisher.md)
- [x] [239 — Report node health, resources and connected networks](239-node-metrics.md)
- [x] [240 — Report current work, timing and results](240-job-metrics.md)
- [x] [241 — Emit one event per failure occurrence](241-failure-events.md)
- [x] [242 — Accept one command and reject concurrent requests](242-command-slot.md)
- [x] [243 — Expose node operations as telecommands](243-node-commands.md)
- [x] [244 — Document telemetry and commands in two simple tables](244-message-tables.md)
- [x] [250 — Exchange node packets with the generated Station package](250-station-package.md)

## Notes

Group hundreds of data points into roughly 20 cyclic messages per node. Emit failures only when they occur.
