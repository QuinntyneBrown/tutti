# Message envelope and encryption

## Overview

Tutti nodes talk over UDP on a shared local network, where any device can read and send datagrams. This feature defines the one envelope every mesh datagram uses: a fixed binary header, a message body sealed with AES-256-GCM under a key derived from the factory secret, and a hard size limit. A datagram that is foreign, truncated or changed in any bit is rejected and counted before the application sees it.

- **envelope** — the 66-byte header, the encrypted body and the 16-byte authentication tag
- **header** — magic `TUTI`, protocol major version, message type, factory ID, sender node ID, sequence number, HLC timestamp and nonce, in that order
- **mesh key** — HKDF-SHA256 of the factory secret with info `tutti-mesh-v1`, 32 bytes
- **seal / open** — encrypt and authenticate a message into a datagram / check and decrypt a datagram back into a message
- **rejection reason** — why a datagram was dropped: `bad-magic`, `truncated`, `too-large`, `auth-failed` or `malformed`

## Description

- **Layout** (`backend/src/Tutti.Node/Mesh/Envelope.cs`) — `EnvelopeLayout` fixes the offsets: magic 0-3, version 4, type 5, factory ID 6-21, sender 22-37, sequence 38-45, timestamp 46-53, nonce 54-65, then the ciphertext and the tag. Integers are big-endian, and GUIDs are written in RFC 4122 byte order, so every platform reads the same bytes. The overhead is 82 bytes, which leaves 1118 bytes of body at the default 1200-byte maximum.
- **`MeshKey`** — `Derive(secret)` returns `HKDF.DeriveKey(SHA256, secret, 32, info: "tutti-mesh-v1")`. The key is derived once per secret and kept in memory only. Rotating the secret (042) builds a new codec.
- **`EnvelopeCodec`** — built from the mesh key and the maximum datagram size. `Seal(header, message)` writes the body, refuses a datagram over the maximum with `MessageTooLargeException`, writes the header with a fresh random nonce from `RandomNumberGenerator`, and encrypts with the whole header as associated data. `Open(datagram)` checks, in order: the magic (`bad-magic`, without decrypting), the minimum length (`truncated`), the maximum (`too-large`), the tag (`auth-failed`), and the body (`malformed`). Because the header is associated data, any changed bit after the magic fails the tag. A datagram from another factory fails the tag too, because its key is different. The codec has no separate factory-ID check, so all of these get the one reason, `auth-failed`.
- **Messages** (`backend/src/Tutti.Node/Mesh/Messages.cs`) — `MeshMessage` is the base of the typed bodies. This slice defines `Announce` (every field of L2-008), `Leave` and `Ack`. Later slices add their own types and codes to `MeshMessageType`. `MessageBodies` writes and reads each body with a small `BodyWriter` and `BodyReader`: length-prefixed UTF-8 strings, counted lists, and fixed-size integers and GUIDs. The reader ignores trailing bytes after the fields it knows, ready for L2-013. A body that ends early, or has a count that would run past its end, is `malformed`.
- **`MeshInbox`** — reads `IMeshTransport.ReceiveAllAsync`, opens each datagram, and calls the handler only with authenticated messages. Every rejection goes to `MeshMetrics`. A rejection never throws, and never logs per datagram, so a flood of junk costs one counter increment each. An authentic datagram of a type this node does not know is ignored without being counted (L2-013).
- **`MeshMetrics`** — a `System.Diagnostics.Metrics` meter `Tutti.Mesh` with the counter `mesh_rejected_total` tagged by `reason`, plus in-process totals per reason for the health and metrics endpoint (077).
- **Not in this slice** — replay windows and clock skew (030), the real UDP socket (031), sending `Announce` on a timer and the peer list (032), and version handling (033). The codec writes protocol version 1. It does not yet check the version byte apart from authenticating it.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-011`](../../../specs/L2.md#l2-011-message-envelope-and-encryption) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | Every datagram uses the `TUTI` header, is sealed with AES-256-GCM under HKDF-SHA256(secret, `tutti-mesh-v1`) with the header as associated data, and is never larger than 1200 bytes. Tampered, foreign and non-`TUTI` datagrams are rejected before the application sees them. |

## Diagrams

### System context

Peers in the factory share the secret. Other devices on the LAN can send datagrams but cannot make one that authenticates.

![System context — Message envelope and encryption](diagrams/c4-context.png)

### Containers

The mesh code sits between the transport seam and the node services that use messages.

![Containers — Message envelope and encryption](diagrams/c4-container.png)

### Components

The codec does the cryptography. The inbox is the only path from the transport to the application.

![Components — Message envelope and encryption](diagrams/c4-component.png)

### Class structure

Typed messages are sealed into datagrams and opened into an `OpenResult` that holds either a message or a rejection reason.

![Class structure — Message envelope and encryption](diagrams/class.png)

### Seal a message

The size check comes before encryption, so an oversized message never leaves the node.

![Seal a message — Message envelope and encryption](diagrams/sequence-seal.png)

### Receive a datagram

The checks run from cheapest to most expensive. Only an authentic, well-formed message reaches the handler.

![Receive a datagram — Message envelope and encryption](diagrams/sequence-receive.png)
