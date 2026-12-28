# Node settings API and capabilities

## Overview

Each computer's owner decides how much of it the factory may use: its name, whether it takes jobs, how many at once, and labels that describe it. The node keeps these settings, obeys them when it picks work, and tells its peers through its announcements, together with capabilities it works out for itself. The settings drawer (slice 052) is the UI for this API; it already sends this shape.

- **settings** — `name`, `accepting`, `slots`, `labels` and per-agent `defaultModel`, `tiers` (`frontier`, `deep-work`, `balanced`, `fast`) and `timeoutSeconds` overrides
- **capability** — a tag a job can require (L2-022): `os:windows|macos|linux`, `agent:<profile>` for each installed agent, `tool:git`, `tool:dotnet`, `tool:node` when the tool is on `PATH`, and `label:<label>` for each owner label
- **paused** — `accepting: false`; running jobs carry on, nothing new is claimed

## Description

- **`NodeSettingsStore`** (`backend/src/Tutti.Node/Settings/NodeSettings.cs`) — the current settings. The name is the node identity's name (`node_identity`); the rest is one JSON row in the `node_settings` table (migration 5), read once and cached. With no row, a node starts with `Tutti:Worker:Slots` slots (default 1), no labels and no overrides (each agent's effective timeout comes from startup config, which is `null` by default, L2-263); until the owner chooses, it accepts only while it is not in a factory (see [Owner consent to accept jobs](../owner-consent/README.md)). `Save` writes both tables in one transaction, updates `CurrentNode`, publishes the `node` scope (L2-034) and raises `Changed`. Saving `timeoutSeconds: null` for an agent explicitly records timeout-off (`TimeoutOff = true` when startup config set one) so turning the timer off in Settings overrides startup configuration across restarts. `Apply(profile)` returns an agent profile with the owner's model and effective timeout (`TimeSpan?`).
- **`NodeSettingsParser`** — strict, partial validation: every field is optional and replaces the current value; unknown properties are errors; every invalid field is listed with its JSON path (`slots`, `agents[0].timeoutSeconds`, `agents[0].tiers.frontier`). Rules: `name` trimmed, 1-64 characters; `slots` a whole number 1-8 (L2-024 AC4);  `labels` at most 16 of `^[a-z0-9][a-z0-9._-]{0,57}$`, so `label:<label>` fits the 64-character capability pattern; `agents` entries name a known profile and replace its overrides (`null` clears one), `timeoutSeconds` 60-14,400, and optional `tiers` maps only `frontier`, `deep-work`, `balanced` and `fast` to a model string (1-128 characters) or `null`/blank to clear the tier across restarts (L2-311 AC4). The optional `agentPriority` lists every profile name exactly once. Responses order `agents` accordingly and include both effective `tiers` and profile `defaultTiers`. See [agent priority](../../agents/agent-profiles/README.md#rank-agents-on-this-computer).
- **`GET /api/node/settings`**, **`PUT /api/node/settings`** — `200` with the full settings plus the read-only `capabilities`; `400` problem details on invalid input with nothing saved; `503` while storage is unavailable.
- **`NodeCapabilities`** — builds the capability list on demand from the OS, `AgentRegistry`, a `PATH` search through `IProcessEnvironment` (a test seam, so tests decide which tools exist) and the labels.
- **`JobWorker`** — reads the settings each time it fills slots: it claims nothing while paused, never runs more than `slots` jobs, and runs each agent with `Apply(profile)`. It wakes on `Changed`, so turning accepting back on starts work at once. Across the mesh, AC2-AC3 are re-checked by the claim protocol (slice 050).
- **`LocalAnnouncement`** — every `Announce` carries the settings' name, `accepting`, `slots` and `NodeCapabilities.All`, so peers see a change within one announcement interval (2 s).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-024`](../../../../docs/specs/L2.md#l2-024-node-accepting-controls) | [`L1-007`](../../../../docs/specs/L1.md#l1-007-distributed-scheduling-and-claiming) | The owner sets slots (1-8, default 1), turns accepting on or off. Pausing never stops running jobs. AC1: pausing keeps the running job, the next `Announce` shows `accepting: false`, and nothing new is claimed. AC4: `slots` 0 or 9 is a `400`. |
| [`L2-022`](../../../../docs/specs/L2.md#l2-022-capability-matching) | [`L1-007`](../../../../docs/specs/L1.md#l1-007-distributed-scheduling-and-claiming) | Capabilities are generated (`os:*`, `agent:*`, `tool:*`) and extended with the owner's labels. AC3: a label `gpu` is in the next `Announce` as `label:gpu`. |
| [`L2-040`](../../../../docs/specs/L2.md#l2-040-settings-drawer) | [`L1-012`](../../../../docs/specs/L1.md#l1-012-web-user-interface) | The settings drawer changes the name (1-64 characters), accepting, slots, labels and agent profiles; this is its API. |
| [`L2-263`](../../../../docs/specs/L2.md#l2-263-configurable-agent-run-timeout) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | Agent run timeouts are off by default (`timeoutSeconds: null`) and configurable per agent (60-14,400 s); saving `timeoutSeconds: null` overrides startup configuration across restarts. |
| [`L2-311`](../../../../docs/specs/L2.md#l2-311-model-tiers-and-provider-defaults) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | Per-provider model tier overrides (`frontier`, `deep-work`, `balanced`, `fast`) are validated, persisted in SQLite across restarts, exposed alongside `defaultTiers` in `GET`/`PUT /api/node/settings`, and applied by `NodeSettingsStore.Apply`. |

## Diagrams

### Components

The API writes through the store; the worker and the announcement read from it.

![Components — Node settings API and capabilities](diagrams/c4-component.png)

### Class structure

Settings are immutable records; the store owns persistence and change notification.

![Class structure — Node settings API and capabilities](diagrams/class.png)

### Pause this computer

A valid change is saved, the worker re-reads it, and the next announcement carries it to peers.

![Pause this computer — Node settings API and capabilities](diagrams/sequence-pause.png)
