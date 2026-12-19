# Local durable storage and node identity

## Overview

A Tutti node has no server to keep its state for it. Every node therefore stores its own ledger, sequence counters, identity and settings on its own disk, in the operating system's per-user application-data folder. This feature introduces that storage: a SQLite database in write-ahead-log (WAL) mode with schema migrations, the node's stable identity, and the first component of the node's health report.

When the database cannot be opened, the node keeps its local API and UI running so the owner can see the problem, reports storage as unhealthy, and stays out of the mesh.

- **data folder** — the per-user folder that holds `tutti.db`: `%LOCALAPPDATA%\Tutti` on Windows, `~/Library/Application Support/Tutti` on macOS, `$XDG_DATA_HOME/tutti` or `~/.local/share/tutti` on Linux; `Tutti:Data:Directory` overrides it
- **node identity** — the node ID (a UUID v4 created on first start) and the node name (the computer name by default)
- **schema version** — the number of applied migrations, stored in SQLite's `PRAGMA user_version`

## Description

- **`DataOptions`, `IAppDataPaths`, `AppDataPaths`** (`backend/src/Tutti.Node/Storage/AppDataPaths.cs`) — resolve the data folder from `Tutti:Data:Directory` or the per-OS default, and the database path `<data>/tutti.db`. `DefaultDirectory(os, env)` is a pure function so each operating system's rule is unit-tested on any machine.
- **`NodeDatabase`** (`backend/src/Tutti.Node/Storage/NodeDatabase.cs`) — opens connections with `Microsoft.Data.Sqlite`, sets `synchronous = FULL`, `foreign_keys = ON` and a 5 s busy timeout on each connection. `Initialize()` creates the folder, switches the file to WAL and applies the ordered migrations inside a transaction each, bumping `user_version`. Migration 1 creates `node_identity`, a single-row table.
- **`NodeIdentity`, `NodeIdentityStore`** (`backend/src/Tutti.Node/Identity/NodeIdentity.cs`) — `LoadOrCreate()` reads the single identity row, or creates it with `Guid.NewGuid()` (version 4) and `Environment.MachineName`.
- **`StorageStartup`** (`backend/src/Tutti.Node/Storage/StorageStartup.cs`) — a hosted service that runs first. It initializes the database, loads the identity into `CurrentNode` and marks storage healthy. Any exception is logged at Error level with the database path, and storage is marked unhealthy; the exception does not stop the host.
- **`NodeHealth`** (`backend/src/Tutti.Node/Health/NodeHealth.cs`) — holds component health. `CanJoinMesh` is false unless storage is healthy; the mesh slices check it before joining.
- **`NodeEndpoints`** (`backend/src/Tutti.Node/Api/NodeEndpoints.cs`) — `GET /api/node` returns `{ nodeId, name }` (503 while storage is unavailable); `GET /api/health` returns `{ status, storage: { status, detail } }` with lower-case states, and answers 503 when the overall status is `unhealthy`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-018`](../../../../docs/specs/L2.md#l2-018-local-durable-storage) | [`L1-005`](../../../../docs/specs/L1.md#l1-005-replicated-job-ledger) | Each node stores its ledger, its own sequence counter, its node identity and its settings in SQLite (WAL mode), in the operating system's per-user application-data folder. An event is written to disk before it is multicast or acknowledged. This feature implements acceptance criteria 2 and 3; criterion 1 follows with job submission. |

## Diagrams

### System context

The node owner and the operating system's file system are the only parties involved: storage never leaves the computer.

![System context — Local durable storage and node identity](diagrams/c4-context.png)

### Containers

`Tutti.Node` owns the SQLite database file; the UI reads identity and health through the local API.

![Containers — Local durable storage and node identity](diagrams/c4-container.png)

### Components

`StorageStartup` opens the database and loads the identity at start-up; the endpoints read the results from `CurrentNode` and `NodeHealth`.

![Components — Local durable storage and node identity](diagrams/c4-component.png)

### Class structure

Storage types form a small chain from paths to database to identity; health and the current identity are singletons shared with the API.

![Class structure — Local durable storage and node identity](diagrams/class.png)

### Start with healthy storage

On first start the node creates the database and its identity; on later starts it reads the same identity back (L2-018 AC2).

![Start with healthy storage — Local durable storage and node identity](diagrams/sequence-start.png)

### Start with a database that cannot be opened

A corrupt or locked file is logged with its path, storage is reported unhealthy and the mesh stays off, while the API keeps answering (L2-018 AC3).

![Start with a database that cannot be opened — Local durable storage and node identity](diagrams/sequence-unopenable.png)
