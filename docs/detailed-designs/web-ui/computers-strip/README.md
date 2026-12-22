# Computers panel with peers

## Overview

The factory page's **Computers** panel shows this computer and every peer the node has heard from, as the Magic Patterns Factory screen draws them: the network ring over the computers table. Each peer's row says whether it is idle, running a job (linked to the job's drawer), paused, quiet, offline with when it was last seen, or on an incompatible version. It follows the node's peer table live, without a reload. The issue is called "computers strip"; the single-page design made it the Computers panel.

- **peer** — another member of the factory, from `GET /api/peers` (L2-008)
- **suspect** — no announcement for 7 s; **offline** — none for 15 s, or the peer said it was leaving (L2-009)
- **incompatible** — the peer speaks another protocol version (L2-013)

## Description

- **`PeersStore`** (`src/app/core/peers-store.ts`) — `GET /api/peers` into `peers()`, loaded by `FactoryPage` with the jobs and on **Try again**, and reloaded whenever the `peers` scope changes (L2-034). The node publishes that scope when `PeerTable` moves a peer to suspect or offline, so AC1 needs no polling. A failed load keeps the last list. `names()` maps node ids to peer names.
- **Names everywhere** — `namesOf(node, peers)` in `job-view.ts` gives `computerName` the peer names, so job rows, the Activity feed ("Kofi's ThinkPad claimed …", L2-036 AC6), the job toasts and the job detail drawer name peers instead of `node 22222222`.
- **`peerComputerOf(peer, jobs, now)`** — one `ComputerRow` per peer:

  | Peer | State | Status line |
  | --- | --- | --- |
  | `incompatible` | incompatible (warning) | Incompatible version *n* - update Tutti on this computer |
  | `offline` | offline | Offline · last seen *30 s* ago |
  | running a job | running | Running + the job's title, linked |
  | not accepting | paused | Paused · not taking new jobs |
  | otherwise | idle | Idle |

  A `suspect` peer keeps its state and adds "· not heard from for *9 s*" in the warning tone. Slots are `totalSlots - freeSlots` of `totalSlots`; CPU comes from `peer.cpu` (0–100 or null) and latency from `peer.latencyMs` (whole ms or null, omitted when offline). The job title comes from `JobsStore`, or `job <8 chars>` when the list doesn't hold it.
- **`ComputersPanel`** — this computer first (`selfComputerOf`: its slots, `cpu` from `GET /api/node`, `local` latency, running when it runs a job, paused when `accepting` is false, L2-039 AC5–AC6), then the peers in the node's order (by name). The meta reads "*online* of *all* online · *n* running", counting offline and incompatible computers as not online. The ring gets every computer, with `lastSeen` for offline seats, and is `alone="searching"` with the "Other computers will appear here…" note only while there are no peers. The last-seen times follow `Clock.now()`, so they age every second.
- **Job link (AC2)** — the table's `jobOpen` navigates to `/jobs/:id`, the detail drawer.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-039`](../../../../docs/specs/L2.md#l2-039-computers-panel) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The Computers panel shows this computer and every known peer on a network ring and in a table with name, status (`online`, `paused`, `suspect`, `offline`, `incompatible`), what it runs, slots, CPU and latency. |
| [`L2-008`](../../../../docs/specs/L2.md#l2-008-multicast-presence-announcements) | [`L1-003`](../../../../docs/specs/L1.md#l1-003-peer-discovery-and-presence) | `GET /api/peers` lists every peer seen in the current factory; a change is published as the `peers` scope. |

## Diagrams

### System context

Peers announce to the node; the browser reads the node.

![System context — Computers panel](diagrams/c4-context.png)

### Containers

The app turns peers into the library's rows and ring seats.

![Containers — Computers panel](diagrams/c4-container.png)

### Components

One store, one pure view function per computer.

![Components — Computers panel](diagrams/c4-component.png)

### Classes

`PeerInfo` is the API's shape; `ComputerRow` is the library's.

![Classes — Computers panel](diagrams/class.png)

### A peer goes offline

The node decides; the page follows the `peers` scope.

![A peer goes offline — Computers panel](diagrams/sequence.png)

## Notes

- Expanding a row (operating system, agent profiles and versions, capabilities, accepting state, last seen) waits for peers to announce their OS and agents; the table has no expanded row yet.
- CPU and latency are not in the announcement; they stay a dash until the observability slices add them.
- Mocks: `docs/mocks/pages/factory` (default, alone, edge, long). Design system: `computers-table`, `network-ring`, `slots`, `status-dot`.
