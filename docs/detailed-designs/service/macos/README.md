# macOS LaunchAgent

## Overview

On macOS the node runs as a LaunchAgent in the signed-in user's Aqua session. A LaunchDaemon or a background session would run without the user's keychain, so `git` and the agent CLIs would prompt for credentials or fail. launchd starts the node at sign-in and restarts it when it stops. A small menu-bar entry shows the node's address.

- **LaunchAgent** — a launchd job in `gui/<uid>`, defined by a plist in `~/Library/LaunchAgents`
- **`to.tutti.node`** — the node; **`to.tutti.menu`** — the menu-bar entry
- **install folder** — `~/Library/Application Support/Tutti/bin`, beside the data in its parent folder (L2-018)

## Description

- **Install** (`installer/macos/install.sh [--skip-build] [--port <port>]`):
  - It builds the UI and publishes a self-contained node for `osx-arm64` or `osx-x64` into `bin.new`, and compiles the menu-bar entry with `swiftc` if the command line tools are there. Without them it warns, and the node runs anyway.
  - It boots out the old agents (the node stops gracefully and requeues its runs, L2-041 AC2), swaps in the new `bin`, writes both plists and bootstraps them in `gui/<uid>`.
  - It waits up to 20 s for `launchctl print gui/<uid>/to.tutti.node` to show `state = running`, then prints "Tutti is running at http://localhost:7700/". If the node does not start, it fails, naming `~/Library/Logs/Tutti/node.log`.
  - Running it again upgrades.
- **Node plist** (`render_node_plist`):
  - `LimitLoadToSessionType=Aqua` and `ProcessType=Interactive`, so the node runs in the user's session.
  - `RunAtLoad` and `KeepAlive=true`; `ThrottleInterval=5`, so a crash is followed by a restart in under 10 s (L2-041 AC1).
  - `ExitTimeOut=60`, so launchd waits out the 30 s stop grace before it sends SIGKILL.
  - `WorkingDirectory` is `bin`, so `wwwroot` and `appsettings.json` are found.
  - `PATH` comes from the user's login shell, so agents and `git` resolve as they do in Terminal; `ASPNETCORE_ENVIRONMENT=Production`.
  - stdout and stderr go to `~/Library/Logs/Tutti/node.log`. There is no `UserName`: the agent runs as the user (L2-031 AC1).
- **Menu-bar entry** (`TuttiMenu.swift`, `render_menu_plist`) — an accessory AppKit app with no Dock icon, started at load in the Aqua session and not kept alive, so quitting it sticks until the next sign-in. Its menu holds:
  - the status, "Tutti is running" or "Tutti is not answering", from `GET /api/health` every 10 s
  - the address
  - **Open Tutti**
  - **Copy Address**
  - **Hide Menu-Bar Entry**

  This gives the "tray or menu-bar entry" of L2-042 on macOS. It is native OS chrome, so there is no Magic Patterns design for it.
- **Uninstall** (`uninstall.sh`) — boots out both agents (a graceful stop), deletes the plists and `bin`, and keeps the data and logs.
- **Single instance** — if the user also starts `Tutti.Node` by hand, the second copy exits at once ([Service lifecycle](../lifecycle/README.md)).

### Upgrades wait for jobs

`install.sh` and `scripts/deploy-local` let running jobs finish before they unload the node. See [An update waits for running jobs](../lifecycle/README.md#an-update-waits-for-running-jobs).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-031`](../../../specs/L2.md#l2-031-run-in-the-users-session) | [`L1-008`](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | AC1: `~/Library/LaunchAgents/to.tutti.node.plist` with `LimitLoadToSessionType=Aqua` and `KeepAlive=true`, and the service running in `gui/<uid>`. AC3: git uses the user's credential helper without a prompt. |
| [`L2-041`](../../../specs/L2.md#l2-041-background-service-lifecycle) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | AC1 on macOS: restarted within 10 s after it is killed. |
| [`L2-042`](../../../specs/L2.md#l2-042-local-web-host) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | The URL in a menu-bar entry. |

## Diagrams

### Installing on macOS

The installer publishes, writes the agents and waits for launchd to report the node running.

![Installing on macOS — macOS LaunchAgent](diagrams/sequence-install.png)

## Tests

- `tests/service-macos.test.mjs` — the node and menu plists (labels, Aqua, KeepAlive, throttle, exit timeout, program, working folder, PATH, log, XML escaping), `install.sh` and `uninstall.sh` against shims of `launchctl`, `dotnet`, `npm`, `swiftc` and `uname` in a temporary HOME, the failure when the service does not start, and a real `swiftc` compile of the menu-bar entry on a Mac.
- **Manual, on a signed-in Mac** (not automated: it installs a persistent agent for the real user):
  1. Run `install.sh`; `launchctl print gui/$(id -u)/to.tutti.node` shows `state = running`.
  2. `kill -9` the node; it is back and announcing within 10 s.
  3. Queue a job with `git ls-remote` on a private repository the keychain can reach; it succeeds without a prompt.

### Recovery after an interrupted upgrade

L2-058 AC11 applies to the local installer wrapper. The Git hook reads the checkout's boolean `tutti.externalGateway` setting. When enabled it passes `--no-https` so the installer only upgrades the node, menu and CLI. Direct invocations retain their explicit options.

```mermaid
flowchart LR
    A[Git hook or manual deploy] --> B[Acquire exclusive file lock]
    B --> C[Read HEAD and VERSION]
    C --> D[Run installer if needed]
    D --> E{Health version matches?}
    E -->|Yes| F[Record commit]
    E -->|Timeout| G[Fail and preserve previous marker]
```

Use a kernel lock on a separate file in the per-user data directory. The installer inherits the descriptor. Process exit releases the lock even after a kill. Ignore obsolete empty lock directories. Test with a temporary checkout, fake installer and simulated health endpoint.

## Deployment lock lifetime (421)

The deploy-local shell opens descriptor 9, acquires the advisory lock via Python and retains it through health verification. Close the descriptor in each installer child before exec. Build services can outlive their installer. They must never prolong the critical section. Never unlink the lock file, which would allow two locks on different inodes.
