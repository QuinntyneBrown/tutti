# Chunked payload transfer

## Overview

A prompt, a job result, a batch of ledger events or a stretch of agent output is often larger than one 1200-byte datagram. This feature splits such a payload into 1000-byte chunks, sends them to one peer, and rebuilds and checks the payload on the other side, even with 10 % packet loss. The receiver also protects itself: a declared size over 4 MiB is refused before anything is reserved, and a transfer that stalls is dropped after 30 s.

- **transfer** — one payload on its way from one node to one peer, named by a random transfer ID
- **chunk** — up to 1000 bytes of the payload, with the transfer header and its index
- **transfer header** — transfer ID, kind (prompt, result, ledger batch, output), total length, chunk count and the SHA-256 of the whole payload
- **Nack** — a directed message from the receiver that lists missing chunk indexes, or asks for the whole transfer again
- **TransferComplete** — a directed message from the receiver once the payload is rebuilt and checked

## Description

- **Messages** — `TransferChunk` (type 11) is sent by plain unicast. It carries the header, its index and its data, which is 59 bytes plus the data, so 1141 bytes in all with the envelope, under the 1200-byte limit. `Nack` (type 12) and `TransferComplete` (type 13) are `DirectedMessage`s, so the `ReliableMessenger` (034) acknowledges and retries them. A `Nack` lists at most 400 indexes. A larger gap is asked for over several rounds.
- **`TransferService`** (`backend/src/Tutti.Node/Mesh/TransferService.cs`) — one per membership. It is built from the `MeshSender`, the transport, the messenger and the `TimeProvider`.
  - **Send** — `SendAsync(peer, endpoint, kind, payload)` refuses a payload over 4 MiB with `ArgumentException`. Otherwise it hashes the payload, cuts it into chunks, registers an `OutgoingTransfer`, and sends every chunk. It then waits for `TransferComplete`. A `Nack` makes it resend the listed chunks, or all of them for `Whole`. After 500 ms with no word from the receiver, it resends the last chunk as a probe, so a transfer whose chunks were all lost still opens on the receiver. It returns `Completed`, `PeerUnreachable` (when the messenger has marked the peer), or `TimedOut` after 30 s. The chunks are freed in every case.
  - **Receive** — `HandleChunk(received)` looks up the transfer by sender and transfer ID. For a new transfer it first checks the header: total length from 1 to 4 MiB, chunk count equal to the length divided into 1000-byte chunks, index in range, and data length right for the index. A transfer that fails, for example by declaring more than 4 MiB, is refused. Its ID is remembered so later chunks are dropped at once, `mesh_rejected_total{reason="transfer-refused"}` is counted, and nothing is reserved (L2-015 AC2). Only then does the transfer open. Each chunk's bytes are kept once, and later copies are ignored. Since 036 the payload is assembled only when every chunk is in, so `ReservedBytes` counts the chunk bytes held. Every chunk must repeat the same header, or it is dropped.
  - **Check** — once every chunk is in, the SHA-256 is compared. A match raises `Completed(sender, kind, payload)` and sends `TransferComplete`. The ID is kept for 30 s, so a late chunk gets another `TransferComplete` instead of opening a new transfer. A mismatch throws the payload away. The first time, it clears the received map and sends `Nack(Whole)`. The second time, it drops the transfer and counts `transfer-hash-mismatch` (L2-015 AC3).
  - **`Tick()`** — runs every 100 ms on the `TimeProvider`. After 200 ms without filling a new slot, the receiver sends a `Nack` for missing indexes (L2-015 AC5). A duplicate leaves the progress timestamp and held bytes unchanged. Any transfer whose first chunk arrived 30 s ago or more is dropped and its buffer released (L2-015 AC4). `ActiveIncoming` and `ReservedBytes` report the current state for tests and for health (077).
- **Wiring** — presence builds the service with the messenger and passes it `TransferChunk`s from the inbox and `Nack` and `TransferComplete` from `messenger.Received`. The service is reachable as `MeshSession.Current.Transfers`. Replication (044), output streaming (063) and claiming (050) are its first callers.
- **Limits left to hardening** — the cap on all reserved bytes across transfers and senders, and per-sender rates, come with peer input hardening (036).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-015`](../../../specs/L2.md#l2-015-chunked-payload-transfer) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | Payloads larger than one datagram go as a transfer: an ID, a chunk count, the SHA-256 and chunks of at most 1000 bytes. Missing chunks are asked for with `Nack`. Payloads are limited to 4 MiB, and a transfer that is not complete within 30 s is dropped. |

## Diagrams

### System context

Chunks go one way. `Nack` and `TransferComplete` come back as acknowledged directed messages.

![System context — Chunked payload transfer](diagrams/c4-context.png)

### Components

Callers hand the service a whole payload and get a whole payload back.

![Components — Chunked payload transfer](diagrams/c4-component.png)

### Class structure

A chunk is self-describing, so the receiver can check the transfer before it reserves anything.

![Class structure — Chunked payload transfer](diagrams/class.png)

### Transfer with loss

The receiver asks for missing indexes after 200 ms without progress, even if duplicates keep arriving. The sender stops when the receiver confirms the hash.

![Transfer with loss — Chunked payload transfer](diagrams/sequence-loss.png)

### Refusals, mismatch and timeout

Each guard frees or never takes memory.

![Refusals, mismatch and timeout — Chunked payload transfer](diagrams/sequence-guards.png)
