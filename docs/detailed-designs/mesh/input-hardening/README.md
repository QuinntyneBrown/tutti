# Peer input hardening

## Overview

Authentication tells a node that a datagram came from someone with the factory secret. It does not tell the node that the sender is well behaved: a peer may be buggy, out of date or compromised. Any device on the LAN can also send datagrams at any rate. This feature makes the receive path safe against all of that. Decoders check lengths before they allocate. One peer cannot flood the node. A crafted transfer cannot pin memory. A peer's ledger events must pass the same checks as the local API before they are stored. Nothing a peer sends can stop the receive loop.

- **source** — the address and port a datagram came from. Rate limits apply to it before decryption, because the sender ID inside is not yet trusted.
- **token bucket** — 200 tokens a second per source, holding at most 200. Each datagram takes one.
- **reserved bytes** — the memory held by incomplete incoming transfers
- **gate** — the check every ledger event from a peer passes before it reaches the `LedgerStore`

## Description

- **`PeerRateLimiter`** (`backend/src/Tutti.Node/Mesh/PeerRateLimiter.cs`) — a token bucket per source on the injected `TimeProvider`. It refills at 200 a second up to 200. `MeshInbox` calls `TryTake(source)` before opening a datagram. An empty bucket drops the datagram and counts `rate-limit` (L2-046 AC2). It tracks at most 4096 sources. When full, it forgets those that have been idle longest, so spoofed addresses cannot grow it without bound.
- **Decoders** — `EnvelopeCodec.Open` checks the length before it allocates, and the body buffer is at most 1118 bytes. `BodyReader` checks every length and count against the bytes left before it reads or allocates. Every list count now goes through `Count(itemSize)`. Unknown enum values are rejected: `TransferKind` by `Enum.IsDefined`, and message types by returning `unknown-type`.
- **Transfers** — an incoming transfer no longer reserves a buffer of its declared size. It keeps an array of chunk slots and stores each chunk's bytes, at most 1000, as they arrive. The whole payload is assembled only when every chunk is in. That is the one allocation larger than 64 KiB, and it needs every chunk. A new transfer is refused (`transfer-refused`) when the declared sizes of all open incoming transfers would pass 16 MiB, or when 256 are open in all, or when its sender already has 8 open. Finished and refused transfer IDs are remembered for 30 s, but never more than 1024 of them. Admission counts declared sizes, not bytes held so far, so open transfers can never grow past the cap.
- **`MeshInbox`** — each datagram is handled inside a `try`. An exception in decoding counts as `malformed`. An exception from a handler is logged as a warning with the message type, never with the payload. The loop reads the next datagram either way. Only cancellation ends it.
- **`RemoteEventGate`** (`Ledger/RemoteEventGate.cs`) — `Admit(events)` checks each event from a peer: a known event type, a non-empty job ID and origin, a sequence of 1 or more, and a positive timestamp. For `JobCreated` it also runs `JobDraftParser.Check(draft)`, the rules `POST /api/jobs` uses: priority defined, title and prompt present and within 200 and 65,536 characters, repository URL and ref limits, capabilities, dependencies, dedup key and max attempts (L2-046 AC3). Valid events go to `LedgerStore.AppendAll`. Invalid ones are counted as `invalid-event` and logged with the origin, the sequence and the reason. Replication (044) admits every received batch through the gate.
- **Fuzzing** — `PeerInputFuzzTests` builds datagrams of three kinds: random bytes, valid datagrams with random bit flips, and authenticated datagrams whose bodies are random or mutated bodies of every message type. It runs each through `EnvelopeCodec.Open`, the body reader and `TransferService.HandleAsync`, and measures `GC.GetAllocatedBytesForCurrentThread()` around each one. `npm test` runs 100,000 datagrams. Setting `TUTTI_LONG=1` runs 1,000,000.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-046`](../../../specs/L2.md#l2-046-peer-input-hardening) | [`L1-014`](../../../specs/L1.md#l1-014-security) | Peer payloads are untrusted even after decryption. Decoders check lengths before allocating, reject unknown enums, apply the L2-020 field limits, and never throw unhandled. Each peer is limited to 200 datagrams a second. |

## Diagrams

### System context

Both peers and strangers are untrusted.

![System context — Peer input hardening](diagrams/c4-context.png)

### Components

The limiter runs first and the gate runs last. Everything in between checks lengths before it allocates.

![Components — Peer input hardening](diagrams/c4-component.png)

### Class structure

The gate reuses the API's draft rules, so a peer cannot store what the API would refuse.

![Class structure — Peer input hardening](diagrams/class.png)

### One datagram through the guards

Each branch ends with a counted drop or a handled message, and never with a stopped loop.

![One datagram through the guards — Peer input hardening](diagrams/sequence-receive.png)

### Ledger events from a peer

Valid events are stored and invalid ones are counted, in the same batch.

![Ledger events from a peer — Peer input hardening](diagrams/sequence-events.png)

## Workflow-owned file sources (413)

WorkflowProgress creates InputsFrom internally after intersecting it with DependsOn. The public parser rejects this field. For typed peer creations and snapshots, validate the base draft through that same parser without the internal field. Separately require a bounded distinct subset of declared dependencies with the file capability. Check self references and local-only dependencies at admission. Store the original event. The next digest repair can then insert the previously rejected creation and replay subsequent events without generating new job IDs.

### Artifact limits

Use the same configured limits as local publication. Sum in 64 bits. Apply the identical check to results and snapshots. Factory operators should keep upload ceilings consistent across peers, since rejecting an event leaves a gap.
