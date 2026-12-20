# Owner consent to accept jobs

## Overview

When a computer joins a factory, anyone in that factory can queue work for it, and the agent then runs with its owner's local sign-ins. So a newly joined computer takes no work until its owner says yes, after a dialog that spells out what that means. A computer on its own, outside any factory, keeps running the jobs its owner submits to it, as before.

- **consent** — the owner's first "I understand, accept jobs"; its time is recorded as `consentedAt`
- **not chosen** — the owner has never set `accepting`; the default then depends on factory membership

## Description

- **Default accepting** (`NodeSettingsStore`, `backend/src/Tutti.Node/Settings/NodeSettings.cs`) — the saved `accepting` is `null` until the owner sets it. While it is `null`, accepting is `true` for a node with no factory (it runs its own jobs, L2-010 AC3) and `false` for a member of a factory (L2-049 AC1). Once the owner sets it, their choice holds whether the node is in a factory or not, and across leaving and joining.
- **Recording consent** — `PUT /api/node/settings` passes whether the body set `accepting`; a save that only changes, say, the name keeps the default in force. The first save with `accepting: true` records `consentedAt`, which `GET /api/node/settings` returns from then on.
- **Worker** — `JobWorker` already claims nothing while `accepting` is off and wakes when the settings change ([Node settings API and capabilities](../node-settings/README.md)), so consent starts work at once.
- **Consent dialog** (`frontend/projects/tutti/src/app/settings/accept-jobs-dialog`) — the Magic Patterns AcceptJobsDialog on `@tutti/components` `Dialog` and `ConsentList`. The Settings drawer's **Accept jobs from <factory>** switch opens it instead of turning on; **Not now** (focused first) leaves it off; **I understand, accept jobs** sends `PUT { accepting: true }`, is busy while the node answers, and turns the switch on only when the node agrees (L2-049 AC2). Turning accepting off applies at once. The design opens this dialog only from the Settings drawer (`opens_from: node-settings` in the mocks manifest); the computers panel has no accept control.
- **Same user, no elevation** (L2-049 AC3) — `ProcessRunner.StartInfo` starts the agent directly (`UseShellExecute = false`), with no `Verb` (such as `runas`), no `UserName` and the agent's own executable, never `sudo`; so the agent runs as the user who runs the node.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-049`](../../../../docs/specs/L2.md#l2-049-owner-consent-to-run-work) | [`L1-014`](../../../../docs/specs/L1.md#l1-014-security) | A newly joined node is not accepting work until its owner turns accepting on and confirms the warning that remote peers will run agents with this user's local credentials. The agent runs as the user, never with higher privileges. |

## Diagrams

### Class structure

The saved choice is nullable; the default reads factory membership.

![Class structure — Owner consent to accept jobs](diagrams/class.png)

### Consent to accept jobs

The switch asks first; only the node's answer turns it on, and the worker starts at once.

![Consent to accept jobs — Owner consent to accept jobs](diagrams/sequence-consent.png)
