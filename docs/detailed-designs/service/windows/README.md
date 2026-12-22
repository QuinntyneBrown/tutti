# Windows logon task and tray

## Overview

On Windows the node runs while the user is signed in, in their own session, as them, without administrator rights. The installer also opens the mesh ports in Windows Firewall, the one step that needs administrator approval. A per-user Task Scheduler task starts a small tray program at logon. The tray shows the node's address in the notification area, and it keeps the node running. Task Scheduler cannot restart a program sooner than a minute after it fails, which is too slow for L2-041. So the tray supervises the node itself and starts it again 2 s after a crash. The tray's **Quit Tutti** runs the node's graceful stop.

- **logon task**: the scheduled task `Tutti Node`, registered for the current user with a logon trigger
- **tray**: `Tutti.Tray.exe`, a Windows Forms notification-area program, published next to `Tutti.Node.exe`
- **mesh rule**: the inbound Windows Firewall rule `Tutti mesh`. Without it a network with the Public profile drops the other nodes' announcements. Windows never shows its "Allow access?" prompt for a node started by a task, because the node has no window and, under a boot task, runs in session 0.
- **stop event**: a named Windows event the node waits on. Setting it is the Windows equivalent of SIGTERM, because a process without a window cannot be sent Ctrl+C.

## Description

- **`installer/windows/install.ps1`**:
  - With no arguments it quits any running copy, builds the UI and publishes `Tutti.Node`, `Tutti.Cli`, then `Tutti.Tray`, self-contained, into `%LOCALAPPDATA%\Programs\Tutti` (`TUTTI_APP_DIR` overrides). The tray goes second because its runtime, which includes Windows Forms, is a superset of the node's.
  - `-App <dir>` installs an already published folder.
  - Unless `-NoHttps` is passed, it configures local HTTPS at `https://tutti.local` (see [Local HTTPS on Windows and Linux](../local-https/README.md)), combining the `Tutti mesh` firewall rule (L2-031 AC4), the marked `hosts` entry, and `LocalMachine\Root` CA trust into one elevated step.
  - `-Uninstall` removes the task, the gateway configuration, the mesh rule, and Tutti's marked `hosts` entry, and keeps `%LOCALAPPDATA%\Tutti`.
- **`installer/windows/lib.ps1`**:
  - `Get-TuttiTaskXml` renders the task:
    - a `LogonTrigger` for the user, with the principal set to `InteractiveToken` and `LeastPrivilege` (L2-031)
    - no time limit, no battery conditions, and `IgnoreNew` for a second start
    - `RestartOnFailure` every minute (`PT1M`, Task Scheduler's minimum), which covers the tray itself failing
  - `Install-TuttiTask` checks that both executables are there, then registers and starts the task. It waits up to 30 s for `/api/health` to answer, or fails and points to `tray.log`.
  - `Get-TuttiMeshPorts` returns the multicast and unicast ports: 47700 and 47701, or `Tutti__Mesh__MulticastPort` and `Tutti__Mesh__UnicastPort` when set (L2-010).
  - `Get-TuttiFirewallCommand -NodePath` returns one PowerShell command that removes any rule named `Tutti mesh`, then adds it again: inbound, UDP, the mesh ports, `-Program` the node, `-RemoteAddress LocalSubnet`, `-Profile Any`, `Allow`. Scoping it to the node and the local subnet keeps it as narrow as the mesh needs, since TTL 1 never leaves the subnet anyway.
  - `Install-TuttiFirewallRule -NodePath` runs that command directly when `Test-TuttiElevated` says the process is an administrator. Otherwise it starts the same PowerShell (`[Environment]::ProcessPath`) with `-Verb RunAs` and the command as `-EncodedCommand`, and waits, so Windows asks once for approval. If the user declines, or the elevated command fails, it writes a warning with the command to run as administrator and returns. The task is already installed, so the install still succeeds.
  - `Uninstall-TuttiFirewallRule` does the same with `Remove-NetFirewallRule`, and does nothing when no `Tutti mesh` rule exists, so an uninstall without the rule never asks for approval.
  - `Uninstall-TuttiTask` first sets `Local\Tutti.Tray.Quit` and waits up to 70 s for the tray to exit, so the node stops gracefully. Then it stops and unregisters the task.
- **`Tutti.Tray`** (`backend/src/Tutti.Tray`, `net10.0-windows`; it builds on any platform with `EnableWindowsTargeting`):
  - **`Program`**: a `Local\Tutti.Tray` mutex allows one tray per session.
  - **`TrayContext`**:
    - The icon is the Tutti logo, from the app's `favicon.ico`.
    - The menu has a status line ("Tutti is running at http://localhost:7700", "…is restarting…", "…is stopping…"), then **Open Tutti** (bold, also on double-click), **Copy address** and **Quit Tutti**. The tooltip repeats the status (L2-042).
    - It also quits when `Local\Tutti.Tray.Quit` is set.
    - It logs to `%LOCALAPPDATA%\Tutti\tray.log`.
  - **`NodeProcess`**:
    - It starts `Tutti.Node.exe` with no window, passing `--Tutti:Service:StopEvent=Local\Tutti.Node.Stop.<tray pid>`.
    - The tray places the node in a Windows job object. Its [limit flags](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_basic_limit_information) apply to the node, agents and their tools. `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` still ends the tree when the tray exits, releasing the instance lock.
    - `JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION` lets a faulting process exit with its exception code without a desktop prompt when no debugger is attached. Only the faulting process exits. An agent can report a tool failure and continue. If the agent itself exits unsuccessfully, the [worker](../../agents/job-worker/README.md) records the failure as usual. The tray keeps its own error mode and leaves machine settings alone.
    - `TrayContext` owns one job handle across restarts. If Windows rejects job creation, configuration or node assignment, the tray records the Windows error code in `tray.log` and continues supervising the node.
- **`Tutti.Service`** (`backend/src/Tutti.Service`, plain `net10.0`, unit-tested on every platform):
  - **`NodeSupervisor`**:
    - It starts the node again 2 s after any exit it did not ask for (L2-041 AC1). After 5 starts within a minute it waits a minute instead, so a broken install does not spin.
    - Cancelling asks the node to stop and waits up to 60 s, which is the 30 s grace plus margin. Then it kills the node and reports that it did.
  - **`NodeAddress`**: the URL from `Tutti__Web__Port`, or port 7700.
- **`StopEventListener`** (in the node): when `Tutti:Service:StopEvent` is set and the OS is Windows, it opens or creates the event. It logs "Listening for stop requests on …", and calls `StopApplication` when the event is set. That runs `NodeShutdown` as for any other stop request (L2-041 AC2), and the node exits with 0. Without the setting, it does nothing.
- **Real check** (Windows 11, arm64; see issue 074):
  - Install with `-App` reported the node running, as an `Interactive` and `Limited` task.
  - After `Stop-Process -Force` on the node, the tray started it again in 2.2 s, and `/api/health` answered at 2.5 s.
  - `-Uninstall` quit in about 1 s, with no kill and no restart, and removed the task.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-031 AC5](../../../specs/L2.md#l2-031-run-in-the-users-session) | [L1-008](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | The Windows tray shall keep unhandled exceptions in the node's process tree from prompting the signed-in user to terminate or debug a program. |
| [`L2-031`](../../../specs/L2.md#l2-031-run-in-the-users-session) | [`L1-008`](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | The node runs as the signed-in user, inside that user's session (Windows: a per-user logon task), so agent CLIs and `git` use the user's credential helpers without prompts. AC4: the installer adds the `Tutti mesh` firewall rule, asking for approval only for that. |
| [`L2-041`](../../../specs/L2.md#l2-041-background-service-lifecycle) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | AC1: a killed node is restarted within 10 s and announces again. AC2: a stop requested by the tray is the graceful stop. |
| [`L2-042`](../../../specs/L2.md#l2-042-local-web-host) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | The node shows its URL in its tray entry. |

## Diagrams

### System context

Task Scheduler starts the tray once per logon; the user reaches the node through the tray.

![System context — Windows logon task and tray](diagrams/c4-context.png)

### Components

The tray's Windows parts are thin, and the supervision they rely on is plain, tested .NET.

![Components — Windows logon task and tray](diagrams/c4-component.png)

### Structure

The supervisor sees the node only through `INodeProcess`, which the tests fake.

![Structure — Windows logon task and tray](diagrams/class.png)

### Logon, crash and quit

A tool crash returns control to the agent. A node crash triggers a restart after about 2 s. Quit and uninstall both go through the node's graceful stop.

![Logon, crash and quit — Windows logon task and tray](diagrams/sequence-crash-and-quit.png)

### Open the mesh ports

The rule is the only part of the install that needs an administrator, so only that command is elevated, and saying no leaves a working node that can see no peers yet, with the command to fix it.

![Open the mesh ports — Windows logon task and tray](diagrams/sequence-firewall-rule.png)
