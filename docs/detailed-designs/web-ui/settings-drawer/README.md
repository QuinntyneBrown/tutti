# Settings drawer

## Overview

**Settings** in the header opens the "This computer" drawer at `/settings` over the factory page, as the MP `SettingsDrawer` draws it. The owner edits this computer's name, slots, job kinds, labels and agent profiles; turns accepting jobs on (after consent) or off; re-checks the agent; and, as a factory member, reveals and copies the join code, rotates the secret or leaves the factory.

- **accepting** — whether this computer claims jobs from the factory; off until the owner consents (L2-049)
- **consent** — the Accept jobs dialog that says peers run agents with the owner's sign-ins

## Description

- **`SettingsDrawer`** (`frontend/projects/tutti/src/app/settings/settings-drawer/`) — the library `Drawer` with `FormField`, `TextField`, `SettingRow` (manual switch), `SegmentedControl` (1-8 slots), `ToggleTags` (job kinds), `TagInput` (labels), `AgentCheck` with Default model and Timeout fields per agent, and a ruled Factory `DrawerSection` with `DescriptionList`, `JoinCode`, Rotate secret and Leave factory.
  - Loads `GET /api/node/settings` (served since issue 047; see [Node settings API and capabilities](../../scheduling/node-settings/README.md)). If that fails, it starts from `GET /api/node` (name, agents) and the spec's defaults: not accepting, 1 slot, every kind, no labels.
  - **Save** checks the name (1-64 characters) and timeouts (whole seconds), then sends `PUT /api/node/settings { name, slots, kinds, labels, agents: [{ name, defaultModel, timeoutSeconds }] }`. `2xx` toasts "Settings saved", reloads the node and returns to `/jobs`; `400` shows field errors; anything else keeps the edits and says "Settings weren't saved." (for `404`: "This version of Tutti can't change these settings yet.").
  - **Accept jobs** applies at once: turning it on opens `AcceptJobsDialog`; turning it off sends `PUT { accepting: false }`.
  - **Check again** calls `POST /api/node/agents/probe` through `NodeInfoStore.probeAgents()` (L2-040 AC4).
  - **Factory** — for a member: name, members, the join code from `GET /api/factory/join-code` (masked, Reveal for 60 s, Copy), Rotate secret (`POST /api/factory/rotate-secret`, then the new code) and Leave factory. Before membership is served, a note says the computer is not in a shared factory yet.
- **`AcceptJobsDialog`** — the MP consent dialog on `Dialog` and `ConsentList`. "I understand, accept jobs" sends `PUT { accepting: true }`; the switch turns on only when the node agrees (L2-049 AC2). Focus starts on Not now.
- **`LeaveFactoryDialog`** — warns how many jobs running here go back to the queue, naming them, and sends `POST /api/factory/leave { runningJobs: "requeue" }` only after Leave factory (L2-040 AC2). Success records `left()`, toasts "Left <name>" and opens `/welcome`.
- **Library additions** — the `log-out` icon; `Switch` gains `labelBefore` (MP New job push row).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-040`](../../../specs/L2.md#l2-040-settings-drawer) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | Settings opens the "This computer" drawer at `/settings`: name, accepting, slots, kinds, labels, agent profiles with Check again, factory name, members, masked join code with Reveal and Copy, Rotate secret and Leave factory. |
| [`L2-049`](../../../specs/L2.md#l2-049-owner-consent-to-run-work) | [`L1-014`](../../../specs/L1.md#l1-014-security) | Accepting turns on only after the owner confirms **I understand, accept jobs**. |
| [`L2-024`](../../../specs/L2.md#l2-024-node-accepting-controls) | L1-007 | `PUT /api/node/settings` sets accepting, slots (1-8) and kinds. |
| [`L2-006`](../../../specs/L2.md#l2-006-leave-a-factory), [`L2-007`](../../../specs/L2.md#l2-007-rotate-the-factory-secret) | L1-002 | Leave with `runningJobs: requeue`; rotate the secret. |

## Diagrams

### Class structure

The drawer owns the form; the two dialogs own their requests.

![Class structure — Settings drawer](diagrams/class.png)

### Save and accept jobs

Accepting applies at once after consent; the rest waits for Save, and a failed save keeps the edits.

![Save and accept jobs — Settings drawer](diagrams/sequence-save.png)

## Open items

- Not served yet: `GET /api/factory/join-code` (039), `POST /api/factory/rotate-secret` (042), `POST /api/factory/leave` (041). The drawer calls them and shows honest failures until they land.
- Members shows the computers this node knows (only itself until presence, issues 032 and 051).
- Consent is asked every time accepting is turned on; recording first-time consent waits for issue 048.
