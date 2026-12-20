# 113 — Epic: Client programs on the home network

**Status:** Completed · **Type:** Epic · **Journey:** J21 · **Effort:** 12 days

Parent epic: [093 — Epic: Client programs run jobs on Tutti](093-epic-client-programs.md)

## Goal

Once the owner turns on home network access, client programs on a phone, tablet or another computer on the home network reach Tutti at the Mac's network name, such as `https://quinns-mac.local:7443`, with a token, over a certificate their device trusts. The Network section of Settings shows the address, the certificate and how to trust it on Android, iOS and computers, and each client's drawer lists the web app origins it may be used from. Calls from the internet are always refused. This epic covers the macOS install; Windows and Linux hosts are out of scope for now.

Journeys served: J21.

## Builds on

Starts when [094](094-epic-client-tokens.md) and [100](100-epic-client-jobs-api.md) are Completed. Runs in parallel with [107](107-epic-live-updates.md) and [118](118-epic-tutti-command.md).

## Slices

Tick a slice when its issue is Completed. Each slice ships on its own and can be tested by a person; work them in this order unless their dependencies allow otherwise.

- [x] [114 — A certificate for the Mac's network name](114-certificate-for-network-name.md) — 2.5 days
- [x] [115 — Accept client calls from the home network, and refuse the internet](115-home-network-access.md) — 4 days
- [x] [116 — Show the owner how to trust the certificate on each device](116-trust-certificate-on-devices.md) — 3 days
- [x] [117 — Allow each web app's origin, set per client token (CORS)](117-cors-per-client-token.md) — 2.5 days

## Requirements

[L2-075](../specs/L2.md#l2-075-certificate-for-the-macs-network-name), [L2-076](../specs/L2.md#l2-076-client-calls-from-the-home-network), [L2-077](../specs/L2.md#l2-077-trust-the-certificate-on-each-device), [L2-078](../specs/L2.md#l2-078-web-app-origins-per-client-token-cors).

## Done when

Every slice above is Completed, its requirements are Implemented in [L2](../specs/L2.md), and the journeys it serves are updated in [journeys.md](../journeys.md).
