# 001 — Issues Viewer

**Status:** Completed · **Type:** Slice · **Journey:** J01 · **Effort:** 3 days

## Goal

Browse the numbered issues in `docs/issues/`, with slice completion and the
linked design documents, from a local web page that stays in step with the
working tree.

## Requirements

- [L2-001](../specs/L2.md#l2-001-index-and-render-issue-files) — index and render issue files
- [L2-002](../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host) — serve the Issues Viewer as a loopback virtual host
- [L2-003](../specs/L2.md#l2-003-synchronise-the-issues-site-automatically) — synchronise the issues site automatically

## Design

- [Implementation of the Issues Viewer](../detailed-designs/developer-tooling/issues-viewer/README.md)

## Tasks

- [x] `scripts/lib/issues-viewer-handler.mjs` — shared handler, `/api/issues`, `/api/doc`, health
- [x] `tools/issues-viewer/server.mjs` — standalone server on `127.0.0.1:4321`
- [x] `tools/issues-viewer/index.html` — rail, filters, slice progress, Markdown, raw view, themes, local folder mode
- [x] `scripts/lib/gateway.mjs` — `issues.<hostname>` virtual host, HTTP 308 upgrade
- [x] `scripts/sync-issues.sh` — atomic mirror and `.deployed-at` stamp
- [x] `scripts/lib/host-launchd.sh`, `.githooks/`, `scripts/deploy` — automatic sync
- [x] Acceptance tests in `tests/`
