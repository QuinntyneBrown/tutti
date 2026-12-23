# Reliable directed messages

## Overview

Some mesh messages go to one peer and must arrive: a claim commit, a cancel request, a request for missing ledger events. UDP loses datagrams, so these messages are acknowledged and retried. The receiver may get a retry after it has already acted, because its `Ack` was lost, so it acts once and acknowledges every copy. When a peer never answers, the sender gives up within 3.5 s and marks the peer `unreachable` until it next announces itself.

- **directed message** — a message sent by unicast to one peer that needs an `Ack`: `ClaimCommit`, `TransferRequest`, `Nack`, `CancelRequest`, `SubscribeOutput`, `EventsRequest`
- **message ID** — a number from the sender's sequence counter (L2-012), the same for every attempt of one message
- **attempt** — one sealed copy of the message. Each attempt is a new envelope with its own sequence number and nonce.
- **backoff** — waits of 200, 400, 800 and 1600 ms between the five attempts, then 400 ms for the last `Ack`

## Description

- **Messages** (`backend/src/Tutti.Node/Mesh/Messages.cs`) — `DirectedMessage` is the base of every directed type. It carries `MessageId`, which `MessageBodies` writes first, as 8 bytes, in each directed body. This slice adds the first directed type, `EventsRequest(origin, fromSeq, toSeq)`, which anti-entropy (045) uses. The others arrive with their slices. `Ack.AckedSequence` holds the message ID it acknowledges.
- **Why not resend the same bytes** — the replay window (030) drops a datagram it has already accepted. If a retry reused the first envelope, a receiver whose `Ack` was lost would drop the retry and never acknowledge it again. Sealing each attempt afresh keeps replay protection and retries independent.
- **`ReliableMessenger`** (`Mesh/ReliableMessenger.cs`) — one per factory membership. It is built from the `MeshSender`, the transport, the `SequenceCounter`, the `TimeProvider` and an `onUnreachable` callback.
  - `SendAsync(peer, endpoint, message)` returns `PeerUnreachable` at once if the peer is marked unreachable. Otherwise it stamps a new message ID, registers a waiter, and makes up to five attempts. After each attempt it waits for the `Ack` or the backoff delay on the injected `TimeProvider`, whichever comes first. With no `Ack` 400 ms after the fifth attempt, at 3.4 s, it marks the peer unreachable, calls `onUnreachable`, and returns `PeerUnreachable` (L2-014 AC2).
  - `HandleAsync(received)` takes every authenticated message from the inbox. An `Ack` completes its waiter, and a late or unknown `Ack` is ignored. A `DirectedMessage` is always acknowledged by unicast to the address it came from. It is raised through `Received` only if its message ID passes the sender's `SequenceWindow`, the same 1024-entry window as the replay guard (L2-014 AC1). Any other message is left to the caller.
  - `MarkReachable(peer)` clears the flag. Presence calls it on every `Announce`.
- **`SequenceWindow`** — the window class from 030, now public and shared by `ReplayGuard` and the messenger.
- **`MeshSession`** — a singleton that holds the current membership's `ActiveMesh` (factory, sender, messenger, transport) while presence runs, and nothing otherwise. Later slices send through `MeshSession.Current.Messenger` and subscribe to `Received`.
- **`PeerTable`** — `Unreachable(peer)` sets the peer's `unreachable` flag and publishes `peers`. `Seen` clears it.
- **Testing** — `SimulatedNetwork.DropWhen(predicate)` scripts loss, for example "the first two datagrams from a to b". Each test advances a `FakeTimeProvider`, so the whole retry ladder runs in milliseconds of real time (L2-014 AC3).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-014`](../../../specs/L2.md#l2-014-reliable-directed-messages) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | Directed messages go by unicast and need an `Ack`. Retries come after 200, 400, 800 and 1600 ms. After 5 attempts the peer is `unreachable` until its next `Announce`. The receiver acts on each message once. |

## Diagrams

### System context

Directed traffic is unicast between two members.

![System context — Reliable directed messages](diagrams/c4-context.png)

### Components

Later slices send through the session's messenger and get messages back from it once each.

![Components — Reliable directed messages](diagrams/c4-component.png)

### Class structure

Every directed message carries its message ID ahead of its own fields.

![Class structure — Reliable directed messages](diagrams/class.png)

### Lost message and lost Ack

A retry is a new envelope with the same message ID, so the receiver acknowledges it again without acting twice. The window retains earlier IDs when a newer request arrives between attempts. For AC4 the test waits for each inbox handler to finish before checking delivery, because the acknowledgement can arrive before the application callback runs.

```mermaid
sequenceDiagram
    A->>B: Request X
    B--xA: Ack X lost
    B->>App: X
    A->>B: Request Y
    B-->>A: Ack Y
    B->>App: Y
    A->>B: Retry X at 200 ms
    B-->>A: Ack X
    Note over B: X already handled
```

![Lost message and lost Ack — Reliable directed messages](diagrams/sequence-retry.png)

### Peer never answers

Five attempts and a final wait take 3.4 s.

![Peer never answers — Reliable directed messages](diagrams/sequence-unreachable.png)
