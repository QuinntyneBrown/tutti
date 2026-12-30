# Implementation of the Issues Viewer

## Overview

Tutti tracks implementation work as numbered Markdown files under `docs/issues/`. The Issues Viewer is a local web application that indexes those files, computes slice completion metrics, renders issue Markdown and linked design documents in the browser, and stays synchronized with the working tree without restarting the local gateway or requiring privileged commands.

- **issue record** — parsed representation of one Markdown file in `docs/issues/`, containing its number, title, status (`open`, `completed`, or `overview`), epic flag, journey code, effort days, checklist counts, and raw Markdown content
- **issues site** — published directory at `<host-root>/data/issues-site` holding an atomic mirror of `tools/issues-viewer/index.html`, `docs/issues/`, `docs/specs/`, `docs/design-system/`, `docs/detailed-designs/`, `docs/journeys.md`, `docs/hosting-macos.md`, and `.deployed-at`
- **issues virtual host** — loopback HTTPS virtual host at `issues.<hostname>` served by `scripts/lib/gateway.mjs` from the issues site without issuing `__Host-Tutti` cookies or proxying requests to `Tutti.Api`
- **local folder mode** — browser-only fallback activated when `tools/issues-viewer/index.html` opens directly from disk without an HTTP API, reading selected `.md` files through a `webkitdirectory` file input

The feature operates in two runtime modes. In permanent host mode, `scripts/lib/gateway.mjs` routes requests targeting `issues.<hostname>` to the shared handler while `scripts/sync-issues.sh`, the `com.tutti.issues-sync` macOS `LaunchAgent`, and Git hooks keep the issues site current. In standalone mode, `tools/issues-viewer/server.mjs` mounts the same handler directly against the repository checkout on `127.0.0.1:4321`.

## Description

Six concrete artifacts implement the vertical slice from repository Markdown files to the browser interface.

- **`tools/issues-viewer/index.html`** — single-page browser application that implements the Tutti (Magic Patterns) design system, the same one as the Tutti UI. It links only `docs/design-system/tokens/tokens.css` and styles its own components in self-contained BEM blocks (`app-header`, `lockup`, `rail`, `stats`, `meter`, `issue-list`, `issue-row`, `status`, `tag`, `segmented`, `button`, `search`, `toolbar`, `document`, `notice`, `markdown`) that use only design tokens, with no utility-class framework. It fetches `/api/issues` on load, filters records by status (`all`, `open`, `completed`), text search, and `hideEpics`, computes slice completion progress, renders Markdown with task checkboxes, tables, code blocks, and internal document links via `renderMarkdown`, toggles between rendered and raw Markdown (`showRaw`), supports light and dark themes (`t` or the header toggle; `data-theme` on `<html>`, saved in `localStorage`, otherwise following the OS with dark as the default) and search focus (`/`), displays the formatted `.deployed-at` timestamp in the left rail footer, and falls back to `parseClientIssue` in local folder mode.
- **`scripts/lib/issues-viewer-handler.mjs`** — reusable Node.js HTTP request handler factory (`createIssuesViewerHandler(siteRoot)`). It enforces `GET` and `HEAD` methods, sets `Cache-Control: private, no-store` and optional `Strict-Transport-Security`, serves `/` and `/index.html`, serves CSS under `/docs/design-system/` after canonical path containment checks, returns parsed issue metadata and `deployedAt` at `/api/issues` via `listIssues`, `parseIssueMeta`, and `readDeployedAt`, serves linked Markdown files strictly inside `docs/` at `/api/doc?path=...`, and exposes `/__tutti_host/health`.
- **`tools/issues-viewer/server.mjs`** — standalone Node.js HTTP server that binds `127.0.0.1` on `PORT` (default `4321`) and delegates every request to `createIssuesViewerHandler(repoRoot)` with `addHsts: false`.
- **`scripts/lib/gateway.mjs`** — loopback HTTPS and HTTP reverse proxy. When `TUTTI_ISSUES_HOSTNAME` (`issues.<hostname>`) and `TUTTI_ISSUES_ROOT` are configured, it intercepts requests whose `Host` header matches `issuesHostname`, upgrades plain HTTP via `308 Permanent Redirect`, and dispatches HTTPS requests directly to `createIssuesViewerHandler(issuesRoot)` with `addHsts: true`, bypassing `Tutti.Api` proxying and `__Host-Tutti` cookie injection.
- **`scripts/sync-issues.sh`** — idempotent Bash synchronization script that resolves `<host-root>/data/issues-site` (via `TUTTI_ISSUES_SITE_DIR`, `/opt/tutti/data/issues-site`, or `~/.local/share/tutti-host/data/issues-site`), atomically copies `tools/issues-viewer/index.html`, mirrors Markdown and design-system directories with `rsync -a --delete` (or copy fallback), and writes a UTC ISO-8601 `.deployed-at` stamp via temporary-file rename.
- **`com.tutti.issues-sync` and Git hooks** — macOS user `LaunchAgent` rendered by `render_issues_sync_plist` in `scripts/lib/host-launchd.sh` with `WatchPaths` monitoring `docs/issues`, `docs/journeys.md`, and `tools/issues-viewer` (`ThrottleInterval` of `1` second), complemented by `.githooks/post-commit`, `.githooks/post-merge`, and `./scripts/deploy`.

### On the installed gateway

On a Mac where Tutti is installed with `installer/macos/install.sh` (L2-058), the installed gateway serves the issues virtual host, so the permanent host needs no `sudo`, no `mkcert` and no second gateway on ports 80 and 443 (L2-002 AC5, L2-003 AC5, issue [131](../../../issues/131-issues-host-on-installed-gateway.md)). `./scripts/deploy` and its `com.tutti.*` agents remain for a Mac without the installer.

- **Name** — `issues.<host>`, so `issues.tutti.local` by default. `render_mdns_plist <hostname> [<label>] [<service-name>]` in `installer/macos/launchd.sh` renders a second Bonjour agent, `to.tutti.issues-mdns`, which runs `dns-sd -P "Tutti Issues" _https._tcp local 443 issues.tutti.local 127.0.0.1`. The name resolves to this Mac's loopback only.
- **Site** — `scripts/sync-issues.sh --target` prints the folder it publishes to, as it resolves it. The installer runs the script once, then gives that folder to the gateway as `TUTTI_ISSUES_ROOT` and to the sync agent as `TUTTI_ISSUES_SITE_DIR`. The Git hooks resolve the same folder by default.
- **Gateway** — `render_gateway_plist` takes the issues site as a sixth argument and sets `TUTTI_ISSUES_HOSTNAME=issues.<host>` and `TUTTI_ISSUES_ROOT`. The gateway is unchanged otherwise: the issues host is answered on the loopback HTTPS listener (port 443), redirected on port 80, and refused with `421` on the network listener (port 7443).
- **Certificate** — the gateway's certificate keeper (`createCertificateKeeper` in `scripts/lib/network-cert.mjs`) takes `extraHostnames`. `startGateway` passes `[issuesHostname]`, so `network.pem` also names `issues.<host>`, and `certificateCovers` asks for it, which issues the certificate again when one kept from before lacks the name. `issue_network_cert` in `local-ca.sh` takes the extra names after the address. Tutti's local certificate authority, which the installer already trusts in the login keychain, signs it.
- **Sync** — `render_issues_site_plist <repo-root> <site-dir> <log-dir>` renders `to.tutti.issues-sync`: `/bin/bash <repo-root>/scripts/sync-issues.sh --quiet` with `WatchPaths` on `docs/issues`, `docs/journeys.md` and `tools/issues-viewer`, a `ThrottleInterval` of 1 second, and its log in `~/Library/Logs/Tutti/issues-sync.log`.
- **Uninstall** — `uninstall.sh` boots out and removes `to.tutti.issues-mdns` and `to.tutti.issues-sync`. The published site stays, like the rest of the data.

### Look and layout

The Issues Viewer follows the Magic Patterns file **Tutti Peer Network Branding** (Tutti App and Tutti Logo designs), as `AGENTS.md` requires.

- **Header** — the Tutti lockup (ring of five Signal nodes and the wordmark in `--color-brand-ink`, drawn inline from `shared/tutti/brand.tsx`), the title "Issues", and an icon button that toggles the theme.
- **Surfaces** — dark Night canvas by default and Paper in light, flat surfaces separated by 1px `--color-border-default` lines, 36px controls, a 32px search field, 28px segmented options, and 12px-radius document cards.
- **Type** — Inter for text; JetBrains Mono for machine facts (issue numbers, statuses, journeys, effort, checklist counts, paths, totals, the deployed-at stamp).
- **Status labels** — a dot and a mono label: Open is a hollow muted ring, In progress is Signal (an open issue whose status line says "In progress" or whose checklist is partly ticked), Completed is ok green, Overview is subtle. The status filter still works on the parsed `open`/`completed` status.
- **Progress** — slice completion is a rounded meter on the `--color-bg-subtle` track, filled with Signal (ok green at 100%).

### Newest eligible issue (L2-001 AC8)

After fetching, the repository job runs `node scripts/newest-issue.mjs` from its checkout. Resolve origin/main once and read only tracked numbered Markdown blobs at that commit in descending numeric order. The first status line must explicitly say Open and Slice. An optional OS field matches the worker’s Node platform. Print the selected path or exit successfully with empty stdout. Git failures propagate. The caller keeps its existing concurrency check on that path and placement rules. No issue or job is mutated during selection.

![Issue selection](diagrams/newest-issue.png)

## Requirements

The feature realizes the following level-2 (L2) requirements. Each L2 requirement refines its parent level-1 (L1) requirement, cited by identifier.

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-001`](../../../specs/L2.md#l2-001-index-and-render-issue-files) | [`L1-001`](../../../specs/L1.md) | The Issues Viewer shall list every Markdown file in `docs/issues/` except `TEMPLATE.md`, parse each into an issue record, compute slice completion, and render issue Markdown and linked `.md` documents inside `docs/` in the browser, falling back to a selected folder when opened from disk. |
| [`L2-002`](../../../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host) | [`L1-001`](../../../specs/L1.md) | The permanent local macOS host shall serve the Issues Viewer (`tools/issues-viewer/`) as a virtual host at `issues.<hostname>` (e.g., `http://issues.tutti.qb` redirecting via HTTP `308` to trusted `https://issues.tutti.qb`) on the existing loopback gateway without exposing extra ports or weakening `Tutti.Api`'s security boundary; where Tutti is installed, the installed gateway serves `issues.tutti.local`. |
| [`L2-003`](../../../specs/L2.md#l2-003-synchronise-the-issues-site-automatically) | [`L1-001`](../../../specs/L1.md) | The permanent host shall automatically synchronize published issue files whenever any file under `docs/issues/` or `tools/issues-viewer/` changes, or a commit or merge lands, without `sudo` and without restarting the gateway; where Tutti is installed, through the LaunchAgent `to.tutti.issues-sync`. |

## Diagrams

### System context

The author edits issue files in the repository checkout and inspects rendered progress through the Issues Viewer over trusted loopback HTTPS, while macOS `launchd` and Git hooks trigger automatic publishing to the issues site.

![C4 system context for the Issues Viewer](diagrams/c4-context.png)

### Containers

Two serving paths share one handler implementation: the permanent loopback gateway serves `issues.<hostname>` from `<host-root>/data/issues-site` while `server.mjs` serves directly from the repository checkout. `scripts/sync-issues.sh` bridges repository edits into the published issues site without touching `Tutti.Api`.

![C4 container view for the Issues Viewer](diagrams/c4-container.png)

### Components

Inside the gateway and viewer runtime, host-header dispatch routes `issues.<hostname>` traffic straight to `issues-viewer-handler.mjs`, which enforces directory containment before reading Markdown or CSS files and returns JSON consumed by the browser client.

![C4 component view for the Issues Viewer](diagrams/c4-component.png)

### Class structure

`IssuesViewerHandler` parses Markdown into `IssueMeta` objects and serves `IssuesPayload` and `LinkedDocPayload` responses consumed by `IssuesViewerClient`, while `IssuesSyncPipeline` populates the published site root.

![Class structure for the Issues Viewer](diagrams/class.png)

### Behaviour — auto-sync and browse issues

Repository file edits trigger `com.tutti.issues-sync` or Git hooks to run `scripts/sync-issues.sh` atomically, after which browser requests to `http://issues.<hostname>` upgrade via `308` and load `/api/issues` and `/api/doc` with strict path validation.

![Sequence diagram for Issues Viewer auto-sync and browsing](diagrams/sequence-auto-sync-and-browse.png)
