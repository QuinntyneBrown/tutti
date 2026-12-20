# Mesh banners and the offline state

## Overview

The factory page tells the user, in banners under the header, when something is wrong between this computer and the rest of the factory, and what to do about it: the factory secret changed while it was away, a peer runs an incompatible version, a peer's clock is off, it lost contact with every peer, it is back in sync, or another member rotated the secret. A computer with no usable network shows the offline ("isolated") state instead of looking for peers. The banners and their copy follow the Magic Patterns Factory screen's `banner` states.

- **looking** — a peer was online since the page opened, and now none is (L2-009)
- **isolated** — the node found no usable network interface (`mesh.mode` `isolated` or `interface-not-found` in `GET /api/health`, L2-010)

## Description

- **`MeshBanners`** (`src/app/factory/mesh-banners/`) — rendered at the top of the factory page, right under the header. It derives a list of banners from `FactoryStore` and `PeersStore`, most urgent first, and renders each as `tutti-banner` (role `alert` for warning and danger, `status` otherwise). Each stays while its condition holds:

  | Banner | Tone | When | Text | Action |
  | --- | --- | --- | --- | --- |
  | secret-changed | danger | `GET /api/factory` says `status: secret-changed` (L2-007 AC3) | Factory secret changed - enter a new join code to rejoin *Studio*. | Enter join code → `/welcome?join=1` |
  | incompatible | warning | a peer is `incompatible` (L2-013) | *Lena's MacBook Air* runs an incompatible version of Tutti (protocol *2*). Update Tutti on that computer to bring it back. | — |
  | clock-skew | warning | a peer's `clockSkew` is true (L2-012 AC3) | *Kofi's ThinkPad*'s clock is more than 2 minutes off this computer's. Its messages are ignored until the clocks agree. | — |
  | looking | warning | looking | Lost contact with the other computers in *Studio*. Looking for them on the network; jobs keep running here. | — |
  | back-in-sync | success | looking ended with a peer online; clears after 10 s | Back in sync with *n* computer(s). | — |
  | secret-rotated | info | `GET /api/factory` came back with a new ID and the same name | The factory secret was rotated. Computers that were offline will need the new join code. | Show join code → `/settings` |

- **`FactoryStore`** — `Factory.status` comes from `GET /api/factory`; `rotated` is set when a reload sees a new factory ID under the same name. The settings drawer records its own rotation with `joined()`, so only rotations by other members raise the banner.
- **Rejoining** — `welcomeGuard` lets a member whose secret changed open `/welcome`, and `WelcomePage` opens the Join dialog at once for `?join=1`. Joining with the new code replaces the membership (L2-007).
- **`MeshStore`** (`src/app/core/mesh-store.ts`) — reads `mesh` from `GET /api/health` when the factory page opens (also from a `503` body). `isolated()` puts the network ring in its `isolated` state ("Working on its own · no network") and the Computers panel note reads "This computer has no usable network, so it's working on its own. It keeps running the jobs queued here and shares them when it's back on the network."
- **`FactoryChangeFeed`** (backend, `Realtime/RealtimeHub.cs`) — publishes the `factory` scope when the membership is set or cleared, when the secret rotates, and when `CurrentFactory.SecretChanged` flips (new `SecretChangedChanged` event), so the page reloads `GET /api/factory` without polling.
- **No peers yet (L2-005 AC4)** — after joining a factory with no online members the ring already reads "No peers found yet" until a peer is discovered.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-007`](../../../specs/L2.md#l2-007-rotate-the-factory-secret) | [`L1-002`](../../../specs/L1.md#l1-002-factory-creation-and-membership) | AC3: a member that missed a rotation shows "Factory secret changed - enter a new join code". |
| [`L2-012`](../../../specs/L2.md#l2-012-replay-protection) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | AC3: the UI shows a clock-skew warning for the peer. |
| [`L2-005`](../../../specs/L2.md#l2-005-show-and-use-a-join-code) | [`L1-002`](../../../specs/L1.md#l1-002-factory-creation-and-membership) | AC4: the UI shows "No peers found yet" until a peer is discovered. |
| [`L2-013`](../../../specs/L2.md#l2-013-protocol-versioning) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | An incompatible peer is listed with its version. |

## Diagrams

### System context

The page reads the node; the node says when membership or peers change.

![System context — Mesh banners](diagrams/c4-context.png)

### Containers

A small backend feed makes membership changes live.

![Containers — Mesh banners](diagrams/c4-container.png)

### Components

Banners are derived, never stored.

![Components — Mesh banners](diagrams/c4-component.png)

### Classes

The banner list is a computed signal over three stores.

![Classes — Mesh banners](diagrams/class.png)

### Lost and found

Losing every peer warns; the first peer back says so for 10 s.

![Lost and found — Mesh banners](diagrams/sequence.png)

## Notes

- The Wi-Fi name in the MP copy ("Looking for them on Harbour Labs 5G") is not served by the node; the text says "on the network".
- MP's clock-skew banner speaks of this computer's own clock and has a **How to fix** action; the node only knows which peer's datagrams were skewed (L2-012), so the banner names the peer and has no action.
- "Back in sync" does not count the job updates that arrived meanwhile; ledger replication (044) would have to report them.
- Mocks: `docs/mocks/notifications/mesh-banner` (looking, back-in-sync, clock-skew, secret-rotated, secret-changed, incompatible) and `docs/mocks/pages/factory/isolated.html`. Design system: `banner`, `network-ring`.
