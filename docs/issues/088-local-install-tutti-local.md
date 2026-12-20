# 088 — Install Tutti on this Mac at https://tutti.local, versioned and redeployed on each completed issue

**Status:** Completed · **Type:** Slice · **Journey:** N/A · **Effort:** 0.5 day

## Goal

Tutti runs on this Mac from sign-in, at `https://tutti.local`. Every commit bumps `VERSION`, and completing an issue here redeploys it.

## Requirements

- [L2-058](../specs/L2.md) — Local install at https://tutti.local
- [L2-054](../specs/L2.md) AC3 — the health report names the version

## Design

- Gateway: `scripts/lib/gateway.mjs` gains an app-host mode (`TUTTI_PUBLIC_HOSTNAME`, `TUTTI_UPSTREAM_HOST`, `TUTTI_GATEWAY_BIND`): it rewrites `Host` and `Origin` to the node's own loopback authority, so the node's DNS-rebinding and CSRF checks (L2-047) stay as they are, and it passes the node's `__Host-` cookies through unchanged. Binding port 443 without root needs the wildcard address on macOS, so the gateway drops every connection whose peer is not loopback.
- Installer: `installer/macos/install.sh` creates a local CA and a `tutti.local` certificate with `openssl` (`installer/macos/local-ca.sh`), trusts the CA in the login keychain once, copies the gateway into `~/Library/Application Support/Tutti/gateway`, and bootstraps `to.tutti.gateway` and `to.tutti.mdns` (`dns-sd -P`).
- Version: `VERSION` at the root; `backend/Directory.Build.props` sets the assemblies' `Version` from it; `/api/health` returns it. `.githooks/pre-commit` bumps the patch; `.githooks/post-commit` runs the installer detached when the commit marks an issue `Completed`, logging to `~/Library/Logs/Tutti/deploy.log`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start — N/A, installation is not a user journey in the UI
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI change
- [x] 4. HTML mocks match the design (UI) — N/A, no UI change
- [x] 5. Design system updated (UI) — N/A, no UI change
- [x] 6. Detailed design written — the Design section above; small enough not to need its own document
- [x] 7. Acceptance tests — N/A at the user's request; checked live instead (Playwright CLI screenshot of https://tutti.local, `curl` of `/api/health`); existing tooling tests green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: installed on this Mac. `https://tutti.local` serves the UI over a trusted local CA; `/api/health` reports `0.1.0`; `http://tutti.local` redirects with 308. The Playwright CLI screenshot shows the Welcome page.
- 2026-12-19: fixes after the first automatic deploy: `bootstrap_agent` retries until launchd has unloaded the old job (it failed with "Bootstrap failed: 5"), `scripts/deploy-local` takes a lock so two deploys never overlap, and the post-commit hook does not deploy while a rebase replays commits.
- 2026-12-20: at the user's request, every commit, merge or rebase on `main` now redeploys (not only a completed issue), through `scripts/lib/deploy-background.sh`; `scripts/deploy-local` skips a commit that is already deployed. The version shows in Settings, under About. Rule added to AGENTS.md.
