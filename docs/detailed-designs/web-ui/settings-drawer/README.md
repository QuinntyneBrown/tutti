# Settings drawer

## Overview

**Settings** in the header opens the "This computer" drawer at `/settings` over the factory page, as the MP `SettingsDrawer` draws it. The owner edits this computer's name, slots, job labels and agent profiles; turns accepting jobs on (after consent) or off; re-checks the agent; and, as a factory member, reveals and copies the join code, rotates the secret or leaves the factory.

- **accepting** — whether this computer claims jobs from the factory; off until the owner consents (L2-049)
- **consent** — the Accept jobs dialog that says peers run agents with the owner's sign-ins

## Description

- **`SettingsDrawer`** (`frontend/projects/tutti/src/app/settings/settings-drawer/`) — the library `Drawer` with `FormField`, `TextField`, `SettingRow` (manual switch for Accept jobs, plus per-agent optional `ariaLabel` for **Stop after a time limit**), `SegmentedControl` (1-8 slots), `TagInput` (labels), `AgentCheck` with Default model, a **Stop after a time limit** switch (off by default) and conditional Timeout (seconds) field per agent, and a ruled Factory `DrawerSection` with `DescriptionList`, `JoinCode`, Rotate secret and Leave factory.
  - Loads `GET /api/node/settings` (served since issue 047; see [Node settings API and capabilities](../../scheduling/node-settings/README.md)). If that fails, the drawer says "Settings didn't load." and keeps **Save** disabled, so defaults never overwrite the saved settings. Edits are never reset by real-time updates: the form is filled once, and only the agents' probe results follow `GET /api/node`.
  - **Save** checks the name (1-64 characters), per-agent model tier values (at most 128 characters), and any enabled agent timeouts (whole seconds 60-14,400, keyed per agent so an invalid entry marks only that agent's field), then sends `PUT /api/node/settings { name, slots, labels, agentPriority, agents: [{ name, defaultModel, timeoutSeconds, tiers? }] }` where `timeoutSeconds` is `null` when the agent's switch is off and `tiers` is sent whenever any tier was changed (`null` for cleared tiers). `2xx` toasts "Settings saved", reloads the node and returns to `/jobs`; `400` shows field errors (including `agents[i].tiers.<slug>` inline per tier); anything else keeps the edits and says "Settings weren't saved. This computer couldn't write them." The node renames itself in the same write, and its next Announce (every 2 s) carries the new name to peers (L2-040 AC1).
  - **Model tiers** (L2-311) — under each agent's **Default model**, a compact **Model tiers** group shows four mono text fields in order: **Frontier** (`frontier`), **Deep Work** (`deep-work`), **Balanced** (`balanced`), and **Fast** (`fast`), pre-filled from `agents[i].tiers`. When any field differs from `agents[i].defaultTiers`, a **Reset to defaults** button restores the provider's built-in defaults in the form (saved only on Save). Tier edits move with the agent when reordered and stay intact on failed Save.
  - **Agent run timeout** (L2-263) — each agent starts with **Stop after a time limit** off when `timeoutSeconds` is `null` and hides **Timeout (seconds)**. Turning the switch on reveals **Timeout (seconds)** pre-filled with `1800` (30 minutes) unless the owner already typed a duration during this edit; turning it off hides the field while retaining the typed draft in memory until saved or cancelled. Each switch uses `ariaLabel` (`Stop <name> after a time limit`) and moves with its agent when reordered.
  - **Accept jobs** applies at once: turning it on opens `AcceptJobsDialog`; turning it off sends `PUT { accepting: false }`.
  - **New jobs** (L2-040 AC6) stages Enter my own title from JobMetadataGenerator. Only a successful Save writes changed preferences to tutti.manualJobTitle. Blocked storage keeps them in memory. Preserve the previous value on cancel and failure. The setting is per browser and does not change API clients.
  - **Agent priority** presents the server's ordered profiles. Move the whole row using the grip or arrow buttons. Announce the new position, keep keyboard focus on that row and disable moves beyond the list. [Agent selection](../../agents/agent-profiles/README.md#rank-agents-on-this-computer) uses the saved order.
  - **Check again** calls `POST /api/node/agents/probe` through `NodeInfoStore.probeAgents()` (L2-040 AC4).
  - **Factory** — for a member: name, members (this computer plus every peer in `PeersStore`, online or not), the join code from `GET /api/factory/join-code` (masked, Reveal for 60 s, Copy), Rotate secret (`POST /api/factory/rotate-secret`, then the new code; `409` says the secret has changed and asks for a new join code) and Leave factory. Before membership is served, a note says the computer is not in a shared factory yet.
- **`AcceptJobsDialog`** — the MP consent dialog on `Dialog` and `ConsentList`. "I understand, accept jobs" sends `PUT { accepting: true }`; the switch turns on only when the node agrees (L2-049 AC2). Focus starts on Not now.
- **`LeaveFactoryDialog`** — warns how many jobs running here go back to the queue, naming them, and sends `POST /api/factory/leave { runningJobs: "requeue" }` only after Leave factory (L2-040 AC2). Success, or `404` (no longer in a factory), records `left()`, toasts "Left <name>" and opens `/welcome`; anything else keeps the computer in the factory and says Tutti didn't answer.
- **Library additions** — the `log-out` icon; `Switch` gains `labelBefore` (MP New job push row).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-040`](../../../specs/L2.md#l2-040-settings-drawer) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | AC1-AC7. Settings opens the "This computer" drawer at `/settings`: name, accepting, slots, labels, agent profiles with Check again, factory name, members, masked join code with Reveal and Copy, Rotate secret and Leave factory. |
| [`L2-263`](../../../specs/L2.md#l2-263-configurable-agent-run-timeout) | [`L1-008`](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | Agent run timeouts are off by default and configurable per agent in Settings (60-14,400 s, pre-filled with 1800 s when enabled). |
| [`L2-311`](../../../specs/L2.md#l2-311-model-tiers-and-provider-defaults) | [`L1-008`](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | AC5. Per-provider **Model tiers** (**Frontier**, **Deep Work**, **Balanced**, **Fast**) are editable, clearable, and resettable to defaults in Settings with inline validation errors. |
| [`L2-049`](../../../specs/L2.md#l2-049-owner-consent-to-run-work) | [`L1-014`](../../../specs/L1.md#l1-014-security) | Accepting turns on only after the owner confirms **I understand, accept jobs**. |
| [`L2-024`](../../../specs/L2.md#l2-024-node-accepting-controls) | L1-007 | `PUT /api/node/settings` sets accepting, slots (1-8). |
| [`L2-006`](../../../specs/L2.md#l2-006-leave-a-factory), [`L2-007`](../../../specs/L2.md#l2-007-rotate-the-factory-secret) | L1-002 | Leave with `runningJobs: requeue`; rotate the secret. |

## Diagrams

### Class structure

The drawer owns the form; the two dialogs own their requests.

![Class structure — Settings drawer](diagrams/class.png)

### Save and accept jobs

Accepting applies at once after consent; the rest waits for Save, and a failed save keeps the edits.

![Save and accept jobs — Settings drawer](diagrams/sequence-save.png)

## Tests

- `frontend/projects/tutti/src/app/settings/settings-drawer/settings-drawer.spec.ts` — the fields, members, load and save failures, consent, Check again (AC4), Reveal (AC3), Leave with its warning (AC2), Rotate.
- `backend/tests/Tutti.Acceptance/NodeSettingsTests.cs` — `A_new_name_reaches_peers_within_three_seconds` (AC1).

## Open items

- None for the drawer. Issue 052 completed it against the served endpoints.
