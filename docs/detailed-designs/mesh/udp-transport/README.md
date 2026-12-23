# UDP multicast transport and interface selection

## Overview

Nodes find each other with UDP multicast on the local network and send directed messages by unicast. A laptop often has several network interfaces: Wi-Fi, a Docker bridge, a WSL or Hyper-V switch, a VPN tunnel. Multicast sent on the wrong one never reaches the peers. This feature chooses the right interfaces at start, opens the real sockets behind the `IMeshTransport` seam, and reports what it chose. When the owner's chosen interface is missing, or no interface is usable, the node keeps its local API and UI running.

- **group** — the multicast address and port `239.255.77.77:47700`, with TTL 1, so datagrams never leave the subnet
- **unicast port** — `47701`, where each node receives directed messages
- **usable interface** — up, not loopback, multicast-capable, with an IPv4 address
- **virtual interface** — Docker, Hyper-V and WSL switches, VirtualBox, VMware, and VPN tunnels (WireGuard, Tailscale, ZeroTier, OpenVPN, `tun`, `tap`, `utun`)
- **mode** — `connected` (one or more interfaces chosen), `isolated` (none usable) or `interface-not-found` (the pinned adapter is missing, down or lacks IPv4)

## Description

- **`INetworkInterfaces`** (`backend/src/Tutti.Node/Seams/Seams.cs`) — the seam over the operating system's interface list. It returns `NetworkInterfaceInfo` records: name, description, ID, whether it is up, loopback or multicast-capable, its kind (`Wireless`, `Ethernet`, `Tunnel`, `Other`), its first IPv4 address, and its IPv4 index. `SystemNetworkInterfaces` (`Adapters/`) maps `System.Net.NetworkInformation.NetworkInterface` and calls `RealWorldGuard.Check` first. `FakeNetworkInterfaces` (`Tutti.Testing`) returns a list that the test sets.
- **`InterfaceSelector.Select(list, configured)`** (`Mesh/InterfaceSelection.cs`) — a pure function. With `Tutti:Mesh:Interface` set, it matches the interface's name or ID, ignoring case. The match must be up and have an IPv4 address, even during reselection after a network change. An eligible virtual adapter can still be pinned. A missing or unavailable match bypasses automatic selection and gives `interface-not-found` with the error "Network interface not found". It still returns the available names, for the log. Without a configured name, it keeps every usable interface that is not virtual. `IsVirtual` checks the kind (`Tunnel`) and well-known words in the name or description. No usable interface gives `isolated`.
- **`MeshNetworkStartup`** — a hosted service that runs the selection once at start and stores it in `MeshNetworkStatus`. It logs one line: the chosen interfaces with their addresses at Information, `isolated` at Warning, and a missing interface at Error, naming what was asked for and what exists. Selection never throws. A failure to list interfaces is logged and gives `isolated`. Rebinding when the network changes is slice 066.
- **`UdpMeshTransport`** (`Adapters/UdpMeshTransport.cs`) — the real `IMeshTransport`. `Open(options, selection)` binds a multicast socket to `0.0.0.0:47700` with `ReuseAddress`, so several nodes on one computer can run for testing. It joins the group on each chosen interface by its IPv4 address, and sets TTL 1 with multicast loopback on. Presence (032) drops the node's own datagrams by sender ID. A second socket binds to `0.0.0.0:47701` for unicast. `SendMulticastAsync` sends once per chosen interface after it sets `IP_MULTICAST_IF`. `SendUnicastAsync` sends from the unicast socket, so replies come back to `47701`. Two receive loops write into one unbounded channel, which `ReceiveAllAsync` reads. Datagrams over 1200 bytes are dropped by the codec (L2-011). `LocalEndpoint` is the first chosen address and the unicast port. In `isolated` mode no socket is opened, and sends do nothing.
- **Health** — `GET /api/health` gains `mesh: { mode, interfaces, error }`. `interface-not-found` and `isolated` make the overall status `degraded`, never `unhealthy`, so the API stays up (L2-010 AC2, AC3). The Settings drawer (052) shows the error text.
- **Wiring** — `NodeApp` registers `INetworkInterfaces`, `MeshNetworkStatus` and `MeshNetworkStartup`. `IMeshTransport` resolves lazily to `UdpMeshTransport.Open(...)`, so a socket opens only when presence (032) first uses the mesh. In tests, the fakes replace both seams.
- **Manual check** — the issue records one run of two nodes on two computers on the same Wi-Fi network. Each must receive the other's multicast. The automated socket test is an integration test on loopback (`TUTTI_INTEGRATION=1`).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-010`](../../../specs/L2.md#l2-010-network-interface-selection) | [`L1-003`](../../../specs/L1.md#l1-003-peer-discovery-and-presence) | The node joins the multicast group on every up, non-loopback, multicast-capable IPv4 interface that is not virtual, unless `Tutti:Mesh:Interface` names one. A missing interface is logged and reported, and the local API keeps running. With no usable interface the node runs `isolated`. |

## Diagrams

### System context

The owner can pin the mesh to one interface. Otherwise the node chooses.

![System context — UDP multicast transport and interface selection](diagrams/c4-context.png)

### Components

The selection is a pure function. Start-up stores its result for the transport and the health endpoint.

![Components — UDP multicast transport and interface selection](diagrams/c4-component.png)

### Class structure

The transport depends only on the options and the selection, never on the OS interface list.

![Class structure — UDP multicast transport and interface selection](diagrams/class.png)

### Choose interfaces at start

Every branch ends with a stored status and a running API.

![Choose interfaces at start — UDP multicast transport and interface selection](diagrams/sequence-start.png)

### Send and receive

Multicast goes out once per chosen interface. Both sockets feed one receive channel.

![Send and receive — UDP multicast transport and interface selection](diagrams/sequence-send.png)
