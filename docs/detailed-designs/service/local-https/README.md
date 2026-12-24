# Local HTTPS on Windows and Linux

## Overview

Each installed Tutti node serves its web interface and local API on `127.0.0.1:7700`. The macOS installer places a loopback HTTPS gateway in front of the node so browsers and the `tutti` command reach the node at `https://tutti.local` over a trusted local certificate. This feature extends that same local HTTPS endpoint to Windows and Linux installations while preserving the loopback-only boundary of the node.

- **local certificate authority** — self-signed X.509 root authority created once per user in the node data directory (`tls/ca.pem` and `tls/ca-key.pem`) to sign local server certificates
- **loopback gateway** — Node.js reverse proxy (`scripts/lib/gateway.mjs`) that listens on `127.0.0.1:443` and `127.0.0.1:80`, enforces `Host` and `Origin` rules, redirects HTTP with `308`, and forwards accepted requests to `127.0.0.1:<port>`
- **gateway configuration** — JSON descriptor (`gateway/gateway.json`) written beside `Tutti.Tray.exe` on Windows so the tray locates `node.exe`, `gateway.mjs`, ports, and TLS files without depending on shell `PATH`
- **hosts marker** — trailing comment `# Added by Tutti` placed on installer-managed `127.0.0.1 <host>` lines in the operating system `hosts` file so upgrades stay idempotent and uninstall leaves unrelated entries untouched

The feature sits in the `service` subsystem alongside the macOS, Windows, and Linux service installers. Every operating system reuses `scripts/lib/gateway.mjs` so DNS-rebinding protection, origin validation, cookie pass-through, and restart retries behave identically everywhere.

## Description

### Shared gateway (`scripts/lib/gateway.mjs`)

- **`isDirectRun(argv1, metaUrl, platform)`** — resolves `argv1` and `fileURLToPath(metaUrl)` and compares them case-insensitively on `win32` so launching `gateway.mjs` with a lowercase or uppercase Windows drive letter starts the listeners reliably.
- **App-host mode** — when `TUTTI_PUBLIC_HOSTNAME`, `TUTTI_UPSTREAM_HOST`, `TUTTI_TLS_CERT`, and `TUTTI_TLS_KEY` are set with `TUTTI_GATEWAY_BIND=127.0.0.1`, `startGateway` binds only `127.0.0.1` on ports `443` and `80`, drops non-loopback sockets before reading, rejects unknown `Host` headers with `421`, rejects foreign `Origin` headers without a client token or CORS preflight with `403`, rewrites `Host` and `Origin` to the loopback node authority, adds `Strict-Transport-Security`, and upgrades plain HTTP requests with `308`.

### Windows service supervision (`backend/src/Tutti.Service`, `backend/src/Tutti.Tray`)

- **`GatewayConfig`** (`backend/src/Tutti.Service/GatewayConfig.cs`) — immutable record loaded by `TryLoad(string path)` from `<app>\gateway\gateway.json`. Exposes `PublicUrl` (`https://<host>` or `https://<host>:<port>` when not `443`) and `ToEnvironment()` producing the `TUTTI_*` environment variables for `gateway.mjs`.
- **`NodeAddress.DisplayAddress`** (`backend/src/Tutti.Service/NodeSupervisor.cs`) — returns `gateway.PublicUrl` when a valid `GatewayConfig` is present, and falls back to `NodeAddress.From(environment)` (`http://localhost:<port>`) when local HTTPS is absent.
- **`NodeSupervisor`** (`backend/src/Tutti.Service/NodeSupervisor.cs`) — accepts an optional `processName` (default `"Tutti.Node"`) so the tray supervises both `Tutti.Node.exe` and `Tutti gateway` with identical 2 s crash restart and 5-per-minute backoff.
- **`GatewayProcess`** (`backend/src/Tutti.Tray/GatewayProcess.cs`) — implements `INodeProcess`, starts `node.exe <scriptPath>` with `CreateNoWindow = true`, attaches the process to `WindowsJob`, appends output to `%LOCALAPPDATA%\Tutti\gateway.log`, and terminates the stateless gateway tree on `RequestStop()`.
- **`TrayContext`** (`backend/src/Tutti.Tray/TrayContext.cs`) — loads `<app>\gateway\gateway.json` at startup, displays `NodeAddress.DisplayAddress`, runs the gateway supervisor alongside the node supervisor inside the shared `WindowsJob`, and stops both before exiting.

### Windows installer (`installer/windows/lib.ps1`, `installer/windows/install.ps1`)

- **`Ensure-TuttiLocalCert`** — creates `%LOCALAPPDATA%\Tutti\tls\ca.pem`, `ca-key.pem` (and `ca.pfx` for Windows PowerShell 5.1 key reload) once, and issues `<host>.pem` and `<host>-key.pem` (RSA 2048, SHA-256, `serverAuth`, SAN `DNS:<host>`, 825 days) using .NET `CertificateRequest` without requiring `openssl`. Renews the server certificate when missing, expiring within 30 days, or issued by a different CA.
- **`Resolve-TuttiGatewayBindAddress` and `Test-TuttiGatewayBindAvailable`** — selects a loopback IPv4 address (`127.x.x.x`) for ports `443` and `80`: keeps the existing `gateway.json` address when it is a valid loopback IPv4 address whose ports are free or already held by Tutti's own gateway, otherwise picks the first usable address from `127.0.0.1` and `127.77.0.1`, ignoring non-loopback values and warning if neither is usable.
- **`Install-TuttiGatewayFiles` and `Write-TuttiGatewayConfig`** — copies `gateway.mjs`, `issues-viewer-handler.mjs`, `network-cert.mjs`, and `home-network.mjs` into `<app>\gateway\` and writes `gateway.json` with the resolved `node.exe` path, chosen `bindAddress`, and TLS paths.
- **`Update-TuttiHostsLines` and `Remove-TuttiHostsLines`** — pure line transforms that maintain `<bindAddress> <host> # Added by Tutti` without duplicating an unmarked line for that same address, replacing any earlier Tutti-marked line for another address, and without disturbing unrelated lines.
- **`Get-TuttiElevatedInstallCommand` and `Install-TuttiElevatedSetup`** — combines `Get-TuttiFirewallCommand` (L2-031 AC4), the hosts update command for the chosen `bindAddress`, and `LocalMachine\Root` CA trust into one `Invoke-TuttiElevated` call so Windows prompts for approval once. When declined, the installer warns with the exact command and leaves the node active on `http://localhost:<port>`.
- **`install.ps1`** — accepts optional `-HostName` (default `tutti.local`), `-Port` (default `7700`), and `-NoHttps`. On `-Uninstall`, quits the tray, removes `<app>\gateway`, removes the firewall rule and Tutti's marked hosts entry when present, removes PATH, and preserves `%LOCALAPPDATA%\Tutti`.

### Linux installer (`installer/linux/lib.sh`, `installer/linux/install.sh`)

- **`ensure_linux_local_cert`** — uses `openssl` to create `${XDG_DATA_HOME:-~/.local/share}/tutti/tls/ca.pem` and `ca-key.pem` once (directory mode `700`, private keys mode `600`) and issues `<host>.pem` and `<host>-key.pem` (RSA 2048, SHA-256, `serverAuth`, SAN `DNS:<host>`, 825 days, renewed within 30 days of expiry).
- **`render_tutti_gateway_unit`** — emits `/etc/systemd/system/tutti-gateway.service` running `node <app>/gateway/gateway.mjs` under `User=<user>` and `Group=<group>` with `AmbientCapabilities=CAP_NET_BIND_SERVICE`, `CapabilityBoundingSet=CAP_NET_BIND_SERVICE`, `NoNewPrivileges=yes`, `TUTTI_GATEWAY_BIND=127.0.0.1`, `Restart=always`, and `RestartSec=2`.
- **`update_hosts_content` and `remove_hosts_content`** — maintains `127.0.0.1 <host> # Added by Tutti` idempotently and removes only marked lines on uninstall.
- **`trust_linux_nss_ca`** — imports `ca.pem` into `~/.pki/nssdb` with `certutil` when installed, without elevation, so Chromium-family browsers trust `https://tutti.local`.
- **`render_linux_https_setup_script` and `install_linux_https`** — executes `/etc/hosts` update, system CA installation (`update-ca-certificates` or `update-ca-trust`), and `tutti-gateway.service` activation in one root or `sudo` invocation. When elevation is unavailable or declined, the installer leaves `tutti-node.service` active and prints the single `sudo` command needed to complete HTTPS setup.
- **`uninstall_linux_https`** — stops and removes `tutti-gateway.service`, removes the system CA file, removes `<app>/gateway`, removes Tutti's marked `/etc/hosts` lines, and preserves `${XDG_DATA_HOME:-~/.local/share}/tutti`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| `L2-058` | `L1-013` | On Windows and Linux, the installers shall serve the local Tutti node at `https://tutti.local` through `scripts/lib/gateway.mjs` bound to `127.0.0.1` on ports 443 and 80, using a per-user local CA and `serverAuth` certificate (RSA 2048, SHA-256, valid at most 825 days, renewed within 30 days of expiry), marked `hosts` entries, OS CA trust, crash-supervised gateway execution, safe non-elevated fallback, `--no-https`/`-NoHttps` opt-out, and clean uninstall preserving user data. |
| `L2-041` | `L1-013` | The service supervisor shall restart a crashed gateway within 10 s and stop both node and gateway cleanly on quit or uninstall. |
| `L2-042` | `L1-013` | The node itself shall continue listening only on loopback (`127.0.0.1` and `[::1]`) while the tray displays `https://tutti.local` when local HTTPS is configured. |

## Diagrams

### System context

A local owner accesses Tutti through a browser or the `tutti` CLI at `https://tutti.local`. The operating system resolver directs the hostname to loopback, and the operating system trust store validates the local certificate authority.

![System context — Local HTTPS on Windows and Linux](diagrams/c4-context.png)

### Containers

Each installed computer runs `Tutti.Node` on `127.0.0.1:7700` behind the loopback Node.js gateway on `127.0.0.1:443` and `127.0.0.1:80`. Platform supervision differs only in how the gateway starts: `Tutti.Tray.exe` supervises it on Windows, while `systemd` supervises it with `CAP_NET_BIND_SERVICE` on Linux.

![Containers — Local HTTPS on Windows and Linux](diagrams/c4-container.png)

### Components

The Windows tray shares `NodeSupervisor` and `WindowsJob` across `NodeProcess` and `GatewayProcess`, configured by `GatewayConfig` from `gateway.json`.

![Components — Local HTTPS on Windows and Linux](diagrams/c4-component.png)

### Class structure

`GatewayConfig` provides the typed configuration contract between `installer/windows/lib.ps1` and `Tutti.Tray`. Both `NodeProcess` and `GatewayProcess` implement `INodeProcess` so `NodeSupervisor` manages both lifecycles uniformly.

![Class structure — Local HTTPS on Windows and Linux](diagrams/class.png)

### Windows installation and runtime sequence

The Windows installer writes certificates and `gateway.json` without elevation, starts `Tutti.Tray.exe`, and applies the firewall rule, `hosts` entry, and `LocalMachine\Root` CA trust in a single elevated command.

![Sequence — Windows local HTTPS install and request flow](diagrams/sequence-windows.png)

### Linux installation and runtime sequence

The Linux installer prepares the per-user node unit, certificates, and optional NSS trust without elevation, then applies `/etc/hosts`, system CA trust, and `tutti-gateway.service` in a single privileged step or prints the command when elevation is unavailable.

![Sequence — Linux local HTTPS install and request flow](diagrams/sequence-linux.png)

### Cross-platform installer checks (087)

For L2-057 AC9, use the simulated platform for both URL decoding and path resolution. Only fold case for Windows. In the isolated systemd test environment exclude OpenSSL subjects beginning with `/CN=` from Git Bash argument conversion. Leave filesystem arguments and the installed shell unchanged.

```mermaid
flowchart LR
    A[Platform under test] --> B[Decode file URL]
    A --> C[Resolve command path]
    B --> D[Compare using target case rules]
    C --> D
    E[Git Bash test sandbox] --> F[Preserve certificate subject]
    F --> G[Run real installer against temporary home]
```

Check drive letters, UNC paths, POSIX case sensitivity and the install/uninstall cycle with real certificate creation and a simulated systemd service.

### Windows fixture isolation (087, L2-057 AC10)

Use the temporary application folder for both `-App` and the uninstall default `TUTTI_APP_DIR`. Seed a gateway file and assert cleanup there. Git Bash runs systemd tests under simulated Unix user and group names when the Windows account has no POSIX group. Match each Wi-Fi reader command against the same simulated interface. Exercise the CLI against the existing DocsNode loopback gateway with a selectable certificate name. Its test CA writes PEM files in the test directory, avoiding private key import on Windows.

```mermaid
flowchart LR
    A[Windows installer tests] --> B[Temporary app and gateway]
    C[Network API checks] --> D[Fake ipconfig, netsh or iwgetid]
    E[CLI certificate checks] --> F[DocsNode gateway]
    F --> G[Temporary certificate and key]
```

The Windows runs reproduced failures in the wrong uninstall directory, group lookup, missing SSID and PKCS#12 import. Keep all original trust, hostname and uninstall assertions.

### Windows loopback bind address selection (281, L2-058 AC12)

Another local service on Windows may hold `127.0.0.1:443` or `127.0.0.1:80`. Re-running `installer/windows/install.ps1` must preserve a working `127.x.x.x` address already saved in `<app>\gateway\gateway.json`, or select `127.77.0.1` when `127.0.0.1` is occupied by another application, and keep the `hosts` entry aligned with that address.

```mermaid
flowchart TD
    A["Read existing gateway.json bindAddress"] --> B{"Valid 127.x.x.x?"}
    B -- Yes --> C["Candidates: existing, 127.0.0.1, 127.77.0.1"]
    B -- No --> D["Candidates: 127.0.0.1, 127.77.0.1"]
    C --> E["Probe ports 443 and 80"]
    D --> E
    E --> F{"Free or held by Tutti gateway?"}
    F -- Yes --> G["Write gateway.json and sync hosts entry"]
    F -- No, more candidates --> E
    F -- None usable --> H["Warn and keep 127.0.0.1"]
```

- **Address validation (`Test-TuttiLoopbackIpv4`)** — accepts canonical dotted-quad IPv4 addresses in `127.0.0.0/8` excluding `.0.0.0` and `.255.255.255`; ignores empty, malformed, IPv6, wildcard, or non-loopback values in an existing `gateway.json`.
- **Port probe (`Test-TuttiGatewayBindAvailable`)** — attempts an exclusive `TcpListener` bind on each required port (`443`, `80`). When a bind fails on Windows, inspects listening TCP connections (`Get-NetTCPConnection`) on that address or `0.0.0.0` and treats the port as available only when every listener belongs to Tutti's own `node.exe` gateway (running `gateway.mjs` or `start.mjs`, or parented by `Tutti.Tray.exe`). Tests override `Test-TuttiGatewayBindAvailable` to isolate from host port usage.
- **Hosts synchronization (`Update-TuttiHostsLines`, `Test-TuttiHostsHasEntry`, `Get-TuttiHostsCommand`)** — strips any stale `# Added by Tutti` lines for another address or hostname, leaves an unmarked `<bindAddress> <host>` line untouched without adding a duplicate, and otherwise appends `<bindAddress> <host> # Added by Tutti` and flushes the Windows DNS cache.
