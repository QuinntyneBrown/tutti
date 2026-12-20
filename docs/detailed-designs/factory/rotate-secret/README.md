# Rotate the factory secret

## Overview

Rotation replaces the factory secret, for example after a computer is lost or a join code was shared too widely. Any member can start it. The new secret travels to every online member inside a message protected by the old key, so only current members can read it. Every node keeps accepting the old key for 60 s, so traffic already in flight is not lost. After that, the old key is retired. A member that was away during the rotation cannot read anything, and is told so by the first member that hears it.

- **seal key**: the key a node uses to send. Each envelope header carries the factory ID of the key that sealed it.
- **accepted key**: a key a node still opens until a given time. These are the old key during the grace period, and the rotating node's new key before it switches.
- **retired key**: the previous key after its grace period. It is kept only to recognise stale traffic.
- **epoch**: the rotating node's hybrid timestamp. Of two rotations, every node keeps the one with the larger (epoch, new factory ID).

## Description

- **Key ring in `EnvelopeCodec`** (`backend/src/Tutti.Node/Mesh/Envelope.cs`): a codec built with a factory ID picks the key by the header's factory ID.
  - The seal key opens normally.
  - An accepted key opens normally until its expiry.
  - A retired key, or an accepted key past its expiry, is still tried. If it authenticates, the datagram is rejected as `stale-key` and the header is returned, so the sender can be answered (L2-007 AC2).
  - An unknown ID is tried with the seal key, as before.
  - `Accept(id, key, until)`, `Switch(id, key, grace)` (the old seal key becomes accepted for the grace period, then retired) and `Retire(id, key)` change the ring under a lock.
  - `MeshSender` stamps the codec's current seal ID. `SealUnder(id, …)` seals with a ring key, for `KeyRetired`.
  - At most 4 entries are kept; the oldest is dropped first.
- **`SecretRotationService`** (`Factory/SecretRotation.cs`):
  - **`RotateAsync`** (`POST /api/factory/rotate-secret`):
    1. Makes S2 and derives ID2. The epoch is `LedgerClock.Now()`.
    2. Writes S2 to the credential store and updates the row: new ID and entry, previous ID and entry, epoch. The entry before the previous one is deleted from the store.
    3. Calls `codec.Accept(ID2, K2, 60 s)`.
    4. Sends `SecretRotation(S2, epoch)` with `ReliableMessenger` to every online or suspect peer, in parallel, sealed with K1.
    5. Calls `codec.Switch(ID2, K2, 60 s)` and `CurrentFactory.Rotate(membership)`, unless a larger rotation arrived meanwhile.
    6. Answers `200 { factoryId, name, unreachable }` within 3.4 s (AC1).
  - **`ApplyAsync`**: handles a received `SecretRotation` whose (epoch, ID) is larger than the node's own. It stores the secret, updates the row, switches the codec and calls `Rotate`. A smaller or equal one is ignored. The `Ack` has already gone back under K1.
  - **`MarkSecretChanged`**: persists the flag and sets `CurrentFactory.SecretChanged`. A node in no factory gets `404`. A node whose secret has changed gets `409` on rotation; joining with a new code (039) replaces its membership.
- **`CurrentFactory.Rotate(m)`**: replaces the membership and raises `Rotated`, not `Changed`. So presence keeps its session, its peers and its sequence numbers, and sends no `Leave` that would mark the node offline.
- **`PresenceService`**:
  - It builds the codec with the membership's ID and adds its retired key.
  - It passes `SecretRotation` from `ReliableMessenger.Received` to `ApplyAsync`.
  - On `KeyRetired` under its seal key, it calls `MarkSecretChanged` (AC3).
  - Through the inbox's new `onStale` hook, it answers a stale sender with `KeyRetired` under that key, at most once every 10 s per sender.
  - Its message filter accepts every factory ID the codec knows, instead of one fixed ID.
- **Messages**: `SecretRotation` (type 14, directed: message ID, 32-byte secret, epoch) and `KeyRetired` (type 15, empty).
- **Storage**: a migration adds `previous_factory_id`, `previous_entry`, `epoch` and `secret_changed` to `factory_membership`. `FactoryService.RestoreAsync` reads the previous secret as the retired key and restores the flag.
- **Limits**: a node that misses two rotations in a row cannot be told, because members keep only one previous key. It sees its peers go offline. The UI text "Factory secret changed - enter a new join code" is the banner in [067](../../../issues/067-mesh-banners.md); the drawer button is in [052](../../../issues/052-node-settings-drawer.md).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-007`](../../../specs/L2.md#l2-007-rotate-the-factory-secret) | [`L1-002`](../../../specs/L1.md#l1-002-factory-creation-and-membership) | Any member rotates the secret. It reaches online peers under the old key within 5 s. The old key works for 60 s, then counts as `stale-key`. A member that missed it learns that the secret changed. |

## Diagrams

### System context

The new secret only ever travels under the old key, to nodes that already held it.

![System context — Rotate the factory secret](diagrams/c4-context.png)

### Components

The codec's key ring is what makes the grace period and stale detection work without restarting presence.

![Components — Rotate the factory secret](diagrams/c4-component.png)

### Class structure

The membership carries the epoch and the retired key, so both survive a restart.

![Class structure — Rotate the factory secret](diagrams/class.png)

### Rotating with peers online

The rotating node accepts the new key before sending it, so peers that switch first are never unheard.

![Rotating with peers online — Rotate the factory secret](diagrams/sequence-rotate.png)

### A member that missed the rotation

The stale node's own key tells it that the key is retired. Nothing else is readable to it.

![A member that missed the rotation — Rotate the factory secret](diagrams/sequence-stale.png)
