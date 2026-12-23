# Replay protection and hybrid logical clock

## Overview

An authentic datagram that someone captured and sends again is still authentic, so encryption alone does not stop replays. This feature makes every node accept each sender's datagram at most once, rejects datagrams whose timestamp is too far from the receiver's clock, makes sure a node never reuses a sequence number after a restart, and merges the timestamps it accepts into a hybrid logical clock (HLC). With the HLC, ledger events keep causal order even when computer clocks differ by up to 60 s.

- **sequence number** — the per-sender counter in the envelope header (L2-011). It starts at 1 and only grows.
- **window** — for each sender, the highest sequence number accepted and a 1024-bit map of which of the 1024 numbers up to it have been seen
- **skew** — the difference between a datagram's HLC wall time and the receiver's physical clock. More than 120 s is rejected.
- **block** — 1000 sequence numbers reserved at once. The end of the block is on disk before any number in it is used.
- **HLC** — the 64-bit timestamp of the ledger: Unix milliseconds in the high 48 bits and a counter in the low 16 (L2-016)

## Description

- **`ReplayGuard`** (`backend/src/Tutti.Node/Mesh/ReplayGuard.cs`) — `Check(sender, sequence, timestamp)` returns `null` to accept, or `replay` or `clock-skew`. The skew check runs first and uses the injected `TimeProvider`. A skewed datagram flags its sender in `SkewedPeers`, and the next accepted datagram from that sender clears the flag. The peer list (032) reports the flag, and the banner (067) shows it. The window check then works on a `SenderWindow` per sender: a number above the highest moves the window forward, a number inside the window is accepted once, and a number 1024 or more below the highest is a replay. A sequence number of 0 is never valid. Senders are kept in a dictionary under one lock. Each entry is 136 bytes, so even thousands of senders stay small.
- **Readiness after correction (L2-012 AC4)** — `PeerTable.Snapshot()` reads the current skew set. `FactoryDiagnostics.Computers()` passes the flag into each worker view. An in-range replay leaves the block in place. After a fresh sequence passes both checks, the next snapshot drops only that sender’s skew block. Status, reachability, capacity and capability checks still apply.
- **Order of checks** — `MeshInbox` opens the datagram first, so only authenticated datagrams reach `ReplayGuard`. A forged datagram cannot move a window or set a skew flag. After the guard accepts it, the inbox calls `LedgerClock.Receive(timestamp)` and then the handler. Rejections go to `mesh_rejected_total{reason}` with `replay` or `clock-skew`.
- **`SequenceCounter`** — `Next()` hands out this node's envelope sequence numbers. When the current block runs out, it writes `reserved_through + 1000` to the `mesh_sequence` table and commits before it returns the first number of the new block. A restart reads `reserved_through` and starts after it. The numbers left in the old block are skipped and never reused (L2-012 AC2). Ledger event sequences are separate: they have no gaps, and they are taken inside the ledger's write transaction (L2-016).
- **`LedgerClock.Receive(remote)`** — the HLC merge rule. The new value is the largest of the physical time (counter 0), the last issued value plus one, and the remote value plus one. `Now()` keeps its rule: the physical time if that is later, else the last value plus one. Every timestamp the node issues after it has seen an event is therefore later than that event, whichever clock is ahead (L2-016 AC3). Skew beyond 120 s is rejected before the merge, so one peer cannot pull the clock far forward.
- **`MeshSender`** — builds the envelope header for this node: the factory ID, this node's ID, `SequenceCounter.Next()` and `LedgerClock.Now()`. Then it seals the message with the codec. Presence (032) and replication (044) send through it.
- **Not in this slice** — `GET /api/peers` and the clock-skew warning in the UI come with presence (032) and mesh banners (067). Until then, `ReplayGuard.SkewedPeers` is the API.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-012`](../../../specs/L2.md#l2-012-replay-protection) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | A per-sender 1024-entry sliding window rejects replays. A timestamp more than 120 s from the receiver's clock is rejected. Sequence numbers are persisted before use, so a restart never reuses one. |
| [`L2-016`](../../../specs/L2.md#l2-016-ledger-events-and-deterministic-job-state) | [`L1-005`](../../../specs/L1.md#l1-005-replicated-job-ledger) | AC3: with clocks that differ by up to 60 s, the HLC order of events matches their causal order. |

## Diagrams

### System context

Peers' clocks drift. Someone on the LAN can capture and resend datagrams.

![System context — Replay protection and hybrid logical clock](diagrams/c4-context.png)

### Components

The inbox runs the codec, the guard and the clock, in that order. The sender stamps outgoing headers.

![Components — Replay protection and hybrid logical clock](diagrams/c4-component.png)

### Class structure

The guard keeps one small window per sender.

![Class structure — Replay protection and hybrid logical clock](diagrams/class.png)

### Accept a datagram once

The skew check runs before the window check. Only a new datagram reaches the clock and the handler.

![Accept a datagram once — Replay protection and hybrid logical clock](diagrams/sequence-receive.png)

### Sequence numbers across a restart

A restart starts after the last reserved block, so the first datagram after a restart has a higher sequence number than any before it.

![Sequence numbers across a restart — Replay protection and hybrid logical clock](diagrams/sequence-restart.png)
