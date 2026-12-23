# Interface changes, sleep and wake

## Overview

Laptops move between access points, docks and hotspots, and they sleep. Each move can change the computer's address, and waking often leaves sockets bound to an address that is gone or without their multicast group membership. Without help, the node would sit silent until restarted, and peers would mark it offline. The node watches for both events. When one happens, it selects its interfaces again, opens its sockets again, joins the group again and announces at once. Peers then see it at its new address within a few seconds.

- **network event**: an operating system notice that an address changed, or a wake from sleep
- **rebind**: closing the mesh sockets and opening them on the newly chosen interfaces, joining the multicast group on each

## Description

- **`INetworkEvents`** (`backend/src/Tutti.Node/Seams/Seams.cs`) raises `AddressChanged` or `Resumed`. Tests use `FakeNetworkEvents`.
- **`SystemNetworkEvents`** (`Adapters/SystemNetworkEvents.cs`):
  - It starts when the first listener subscribes.
  - Address changes come from `NetworkChange.NetworkAddressChanged`.
  - A wake is a gap of more than 10 s in the wall clock between ticks 1 s apart. This needs no window message pump, so it works in a service on Windows, macOS and Linux alike.
- **`NetworkChangeMonitor`** (`Mesh/NetworkChangeMonitor.cs`, a hosted service):
  - It timestamps queued events with the monotonic clock. At each timer expiry it drains new notifications, retains any wake and waits out the remaining 500 ms since the latest event (AC3). Continuous notifications can defer a rebind for at most 4 s from the first event, leaving a second for announcement within the 5 s target.
  - It selects interfaces again with `InterfaceSelector` (L2-010) and records the selection in `MeshNetworkStatus`.
  - It calls `IMeshTransport.Rebind` and then `AnnounceSignal.Now()`.
  - It logs `Network address changed; rejoined the mesh on …` or `Woke from sleep; rejoined the mesh on …`, or a warning when no interface is usable.
- **`IMeshTransport.Rebind(interfaces)`**:
  - `UdpMeshTransport` keeps its sockets in a binding that it replaces whole: it closes the old sockets, opens new ones and joins the group on each interface. Received datagrams keep flowing through the same `ReceiveAllAsync` stream, so the mesh session (codec, messenger, transfers) goes on without sending `Leave`.
  - Moving from isolated mode to an interface, or back, uses the same path.
  - A send racing a rebind is a lost datagram, which the protocol already tolerates.
- **`AnnounceSignal`** wakes the announce loop, which otherwise waits 2 s. The announcement carries the new `LocalEndpoint`, and `PeerTable` takes a peer's endpoint from its latest `Announce` (AC1).
- **After sleep** (AC2):
  - Peers marked the node offline while it slept, and may have requeued its jobs when their leases expired (L2-025).
  - Its announcement brings it back online, and anti-entropy brings the requeue.
  - The worker then stops the run the ledger no longer gives it (L2-025 AC4).
- **Simulation**: `SimulatedNetwork.Readdress` and `Sleep`/`Wake` make a member's transport stale until it rebinds, as a real socket bound to a vanished address would be. A node without the monitor stays cut off, which one test checks.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-044`](../../../specs/L2.md#l2-044-interface-changes-sleep-and-wake) | [`L1-016`](../../../specs/L1.md#l1-016-network-resilience) | The node watches for network address changes and wake-from-sleep events. When one occurs, it rebinds its sockets, joins the multicast group again, and sends an `Announce` at once. |

## Diagrams

### System context

The operating system says what changed, and the node tells its peers at once.

![System context — Interface changes, sleep and wake](diagrams/c4-context.png)

### Components

The monitor reuses interface selection and the presence loop, and the transport hides the new sockets behind the same stream.

![Components — Interface changes, sleep and wake](diagrams/c4-component.png)

### Class structure

Two small seams keep the operating system out of the tests.

![Class structure — Interface changes, sleep and wake](diagrams/class.png)

### Rejoining after waking

One event leads to one rebind and an immediate announcement, and leases are left to L2-025.

![Rejoining after waking — Interface changes, sleep and wake](diagrams/sequence-rejoin.png)
