# Create a factory

## Overview

A factory is a group of computers that share one secret. The first computer creates it. Creating a factory makes a 256-bit secret, derives the factory ID from it and stores the secret in the operating system's credential store, never in the node's database, logs or configuration. The node then starts announcing itself in the factory. After a restart it reads the secret back and rejoins without asking the owner again.

- **factory secret**: 32 bytes from a cryptographically secure random source. The mesh key (L2-011) and the factory ID are both derived from it.
- **factory ID**: the first 16 bytes of HKDF-SHA256(secret, info "tutti-factory-id"), as a GUID
- **secret entry**: the name under which the secret is kept in the credential store, `factory-<factoryId>`. The database keeps this name, never the secret.

## Description

- **`FactoryService`** (`backend/src/Tutti.Node/Factory/FactoryService.cs`): `Create(name)`:
  1. Validates the name: present, text, not only whitespace, at most 64 characters. Leading and trailing whitespace is trimmed (L2-004 AC2).
  2. Under a lock, refuses with a conflict if the node is already a member (AC3).
  3. Makes the secret with `RandomNumberGenerator` (AC5) and derives the ID.
  4. Writes the secret to `ISecretStore`. If that fails, it creates nothing and the API answers `503`.
  5. Inserts the `factory_membership` row. If that fails, it deletes the secret entry.
  6. Sets `CurrentFactory`. Presence (032), which waits on it, starts announcing (AC1).
- **`FactoryService.Restore()`**: reads the row and the secret. It checks that the ID derived from the secret matches the stored ID, then sets `CurrentFactory`. If the secret is missing or does not match, it logs an error naming the entry, never the secret, and the node stays out of the factory. It also deletes the stored row (and any secrets still named by it), because a membership without its secret can never be restored, and a stale row would answer `409` to every create and join while `GET /api/factory` answers `404` ([091](../../../issues/091-stuck-in-factory-after-restart.md)). Joining again with a join code for the same factory brings back the same factory ID. If the credential store cannot be read at all, the row stays, so a store that comes back later still restores the membership. **`FactoryRestore`**, a hosted service, calls it at start-up.
- **`FactoryEndpoints`** (`Api/FactoryEndpoints.cs`):
  - `POST /api/factory` answers `201 Created` with `Location: /api/factory` and `{ factoryId, name }`. It answers `400` with problem details naming `name` (unknown properties are also named), `409` for a member, and `503` when storage or the credential store is unavailable.
  - `GET /api/factory` answers `{ factoryId, name }` or `404`.
- **Credential stores** (`Adapters/SecretStores.cs`), chosen by operating system in `SecretStores.ForCurrentPlatform`. Each checks `RealWorldGuard`.
  - **Windows**: Credential Manager through `CredWriteW`, `CredReadW` and `CredDeleteW`. These are generic credentials with target `Tutti/<entry>`, persisted per local machine for the current user. **`WindowsSecretStore`** pairs it with **`WindowsProtectedFileStore`**, which writes `<data>/secrets/<entry>.dpapi` encrypted with DPAPI for this computer (`CRYPTPROTECT_LOCAL_MACHINE`, with fixed entropy) in the user's own data folder. A node started at boot by an S4U scheduled task has no logon credentials, and Credential Manager does not keep what it writes there across a restart; the protected copy does. Reads try Credential Manager first, then the copy; writes go to both, and fail only if the copy fails; deletes remove both ([091](../../../issues/091-stuck-in-factory-after-restart.md)).
  - **macOS**: the login keychain through `/usr/bin/security`. The secret is passed as hex on standard input (`security -i`), never on the command line, so it does not show in the process list.
  - **Linux**: Secret Service through `secret-tool store/lookup/clear` (attributes `service tutti`, `entry <entry>`), with the secret as base64 on standard input. If `secret-tool` is missing or has no session, for example on a headless server, it falls back to **`OwnerOnlyFileStore`**. That store writes `<data>/secrets/<entry>.key` with mode `0600` in a `0700` folder and logs a warning. The file is outside the database, the logs and the configuration.
- **Storage**: migration `factory_membership(singleton, factory_id, name, secret_entry, created_at)`. One row: a node is in at most one factory. Leaving (041) deletes it.
- **Not logged**: no log message includes the secret or the membership record. `FactoryMembership` overrides `ToString` so the secret cannot be printed by accident. AC4 is checked by searching the data folder, the captured logs and the configuration files for the secret in raw, hex and base64 forms.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-004`](../../../specs/L2.md#l2-004-create-a-factory) | [`L1-002`](../../../specs/L1.md#l1-002-factory-creation-and-membership) | A node not in a factory creates one: a 256-bit secret, an ID derived from it by HKDF, and a name of 1-64 characters. The secret lives only in the OS credential store, or an owner-only file where there is none. |

## Diagrams

### System context

The secret goes only to the credential store. The network hears announcements encrypted with a key derived from it.

![System context — Create a factory](diagrams/c4-context.png)

### Components

Creating and restoring both end by setting `CurrentFactory`, which presence waits for.

![Components — Create a factory](diagrams/c4-component.png)

### Class structure

One seam, four stores. Linux falls back to the owner-only file.

![Class structure — Create a factory](diagrams/class.png)

### Creating a factory

The secret is written before the row, so a row never points at a missing secret.

![Creating a factory — Create a factory](diagrams/sequence-create.png)

### Rejoining after a restart

The node rejoins only when the stored secret derives the stored ID.

![Rejoining after a restart — Create a factory](diagrams/sequence-restore.png)
