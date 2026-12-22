# Linux systemd user unit

## Overview

On Linux the node runs as a `systemd --user` unit. The user's own service manager starts it when they sign in, keeps it in their session, and starts it again after a crash. Because the node runs as the signed-in user, agent CLIs and `git` find that user's configuration, keys and credential helpers. One script installs it, and the same script removes it without touching the user's data.

- **user unit**: a unit file in `~/.config/systemd/user`, run by the user's systemd instance rather than the system one
- **published node**: a self-contained `dotnet publish` of `Tutti.Node` for `linux-x64` or `linux-arm64`, with the UI build in its `wwwroot`

## Description

- **`installer/linux/install.sh`**:
  - With no arguments it builds the UI (`npm ci`, `npm run build` in `frontend`) and publishes the node and `tutti` CLI, self-contained, for the processor `uname -m` reports, into `~/.local/lib/tutti-node` (`TUTTI_APP_DIR` overrides). Then it installs the unit.
  - `--app <dir>` installs a node that is already published.
  - Unless `--no-https` is passed, it configures local HTTPS at `https://tutti.local` (see [Local HTTPS on Windows and Linux](../local-https/README.md)).
  - `--uninstall` stops, disables and removes the unit and any local HTTPS gateway setup. The data in `~/.local/share/tutti` stays.
- **`installer/linux/lib.sh`** holds the functions, which the tests source:
  - `render_tutti_unit <app> <path>` prints the unit.
  - `install_tutti_unit <app>` writes the unit atomically, then runs `daemon-reload`, `enable` and `restart`. It waits up to 15 s for `is-active` to print `active` (L2-031 AC2), or fails and names `journalctl --user -u tutti-node.service`.
  - `uninstall_tutti_unit` reverses it.
- **The unit**:
  - `ExecStart` runs the published executable, and `WorkingDirectory` is its folder, so the UI is found in `wwwroot`.
  - `Environment=PATH=…` is the installing shell's `PATH`. A user unit does not read the login shell's profile, so without it, agent CLIs installed in `~/.local/bin` or by version managers would not be found (L2-031).
  - `Restart=always` with `RestartSec=2` brings a crashed node back well within 10 s (L2-041 AC1). `StartLimitBurst=5` in 60 s stops a broken install from spinning.
  - `KillMode=mixed` and `KillSignal=SIGTERM` send the stop to the node alone, which runs its graceful stop ([service lifecycle](../lifecycle/README.md)): it waits up to 30 s for jobs, then stops its agents and requeues their jobs. `TimeoutStopSec=60` leaves it that time, plus margin, before systemd kills what remains.
  - `WantedBy=default.target` starts it at sign-in.
- **Quoting**: `ExecStart` and `Environment` values are double-quoted with `\` and `"` escaped. `WorkingDirectory` takes its value literally and refuses quotes, so it is written as is. In both, `%` is doubled so systemd does not read it as a specifier.
- **Real check** (Ubuntu under WSL, systemd 255, arm64):
  - `install.sh --app` reported `active`, and `systemd-analyze --user verify` passed.
  - After `kill -9`, systemd restarted the node in 2.4 s. It joined the mesh again, and `/api/health` answered 200.
  - `systemctl --user stop` ran the graceful stop, and `--uninstall` removed the unit.
  - This check found that `WorkingDirectory` refuses quotes, which the unit tests now cover.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-031`](../../../specs/L2.md#l2-031-run-in-the-users-session) | [`L1-008`](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | The node runs as the signed-in user, inside that user's session (Linux: a `systemd --user` unit). AC2: after installing on Linux, `systemctl --user is-active tutti-node` prints `active`. |
| [`L2-041`](../../../specs/L2.md#l2-041-background-service-lifecycle) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | AC1: when the node process is killed, the service manager restarts it within 10 s and it announces again. |

## Diagrams

### System context

The owner installs once, and the user's service manager runs the node from then on.

![System context — Linux systemd user unit](diagrams/c4-context.png)

### Components

A thin script around tested functions writes one unit file that points at the published node.

![Components — Linux systemd user unit](diagrams/c4-component.png)

### Structure

The unit's settings each answer one requirement.

![Structure — Linux systemd user unit](diagrams/class.png)

### Install, crash and restart

The installer waits for `active`, and systemd handles every later start.

![Install, crash and restart — Linux systemd user unit](diagrams/sequence-install.png)
