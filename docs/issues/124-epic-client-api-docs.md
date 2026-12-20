# 124 — Epic: Client API docs and examples

**Status:** Completed · **Type:** Epic · **Journey:** J23 · **Effort:** 9 days

Parent epic: [093 — Epic: Client programs run jobs on Tutti](093-epic-client-programs.md)

## Goal

People who write client programs have one reference for the client API, an OpenAPI document that a test keeps true, and tested examples for curl, Node.js, Python and a web app, each showing how to trust Tutti's certificate.

Journeys served: J23, J21.

## Builds on

Starts when [107](107-epic-live-updates.md), [113](113-epic-home-network.md) and [118](118-epic-tutti-command.md) are Completed.

## Slices

Tick a slice when its issue is Completed. Each slice ships on its own and can be tested by a person; work them in this order unless their dependencies allow otherwise.

- [x] [125 — Client API reference and OpenAPI document](125-client-api-reference.md) — 3 days
- [x] [126 — curl examples](126-curl-examples.md) — 1 day
- [x] [127 — Node.js examples](127-node-examples.md) — 1.5 days
- [x] [128 — Python examples](128-python-examples.md) — 1.5 days
- [x] [129 — Web app example for a phone, tablet or computer](129-web-app-example.md) — 2 days

## Requirements

[L2-084](../specs/L2.md#l2-084-client-api-reference), [L2-085](../specs/L2.md#l2-085-curl-examples), [L2-086](../specs/L2.md#l2-086-nodejs-examples), [L2-087](../specs/L2.md#l2-087-python-examples), [L2-088](../specs/L2.md#l2-088-web-app-example).

## Done when

Every slice above is Completed, its requirements are Implemented in [L2](../specs/L2.md), and the journeys it serves are updated in [journeys.md](../journeys.md).
