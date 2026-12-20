# Protocol versioning and incompatible peers

## Overview

Computers in a factory will not all update Tutti on the same day. A node must stay safe and useful when a peer speaks a newer or older major version of the mesh protocol. It never tries to make sense of that peer's messages, and never gives it work. The owner still sees that the peer is there and needs an update. Within one major version, newer nodes can add message types and fields without breaking older ones.

- **major version** — the protocol version byte in the envelope header (L2-011). This build speaks version 1.
- **stable prefix** — the first 38 bytes of the envelope: magic, version, type, factory ID and sender. Every version keeps this layout.
- **incompatible** — the peer status of a node whose datagrams carry another major version
- **unknown type** — an authenticated message whose type byte this build does not know

## Description

- **Version check** (`EnvelopeCodec.Open`) — after the magic and length checks and before any decryption, a version byte other than `EnvelopeLayout.ProtocolVersion` gives the rejection `incompatible-version`. The result carries the clear-text header (version, factory ID, sender) so the caller can report the peer. `DecryptAttempts` does not change. The other fields are not trusted: they are not authenticated.
- **`MeshInbox`** — counts `incompatible-version` in `mesh_rejected_total`, then calls the optional `onIncompatible(from, header)` callback. An authenticated message of an unknown type is dropped without a count and without a log line (L2-013 AC2).
- **Presence** — the callback ignores the node's own ID and any factory ID other than the current one, then calls `PeerTable.Incompatible(sender, from, version)`.
- **`PeerTable.Incompatible`** — a different-version datagram is not authenticated. So that nobody can mark a real peer `incompatible` by spoofing its ID, the call is ignored while the peer is `online` or `suspect` from authenticated messages. Otherwise the peer is stored as `incompatible`, with `protocolVersion` set to the datagram's version, its address, and its name kept if it was known before. `peers` is published when that changes. `Evaluate` turns an `incompatible` peer `offline` 15 s after its last datagram. A later authenticated `Announce` from the same node, for example after it updates, makes it `online` again.
- **Never offered or accepted work** — nothing from an incompatible peer reaches the application, so it cannot claim, create or cancel jobs. Scheduling (049, 050) offers work only to peers whose status is `online`, and an `incompatible` peer is never `online`.
- **Forward compatibility** — `BodyReader` ignores bytes after the fields it knows (029), so a newer build of version 1 can add trailing fields to a message. New message types get new type codes, which older builds ignore.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-013`](../../../specs/L2.md#l2-013-protocol-versioning) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | Messages with another major version are dropped before decryption, and their sender is listed as `incompatible` with its version. Unknown message types and unknown trailing fields within the same major version are ignored. |

## Diagrams

### System context

A newer peer in the same factory is visible but gets no work.

![System context — Protocol versioning and incompatible peers](diagrams/c4-context.png)

### Components

The codec spots the version, the inbox routes it, and presence decides whether to list it.

![Components — Protocol versioning and incompatible peers](diagrams/c4-component.png)

### Class structure

`incompatible` is a fourth peer status.

![Class structure — Protocol versioning and incompatible peers](diagrams/class.png)

### A peer on another version

The header is read in the clear, and an authenticated peer cannot be overridden.

![A peer on another version — Protocol versioning and incompatible peers](diagrams/sequence-incompatible.png)
