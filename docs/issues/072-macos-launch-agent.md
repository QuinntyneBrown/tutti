# 072 — macOS LaunchAgent install

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 3 days

Epic: [070 — Node service and installation](070-epic-node-service.md)

## Goal

An installer puts the node in the user's Aqua session as a KeepAlive LaunchAgent that restarts within 10 s and can use the user's keychain for git.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-031](../specs/L2.md#l2-031-run-in-the-users-session) — Run in the user's session (AC1, AC3)
- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle (AC1)

## Design

- Detailed design: [`docs/detailed-designs/service/macos/README.md`](../detailed-designs/service/macos/README.md)

## Depends on

- [071 — Service lifecycle: single instance and graceful stop](071-service-lifecycle.md)

## Scope

- Self-contained publish, plist, install and uninstall script, menu-bar entry with the URL.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Script tests in `tests/` for the plist (as for the issues host); manual `launchctl` and private-repo checks recorded.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `tests/service-macos.test.mjs` (plists, install and uninstall against a shimmed `launchctl`, menu-bar compile). The live checks are manual, N/A for automation because they install a persistent LaunchAgent for the real user: (1) `install.sh`, then `launchctl print gui/$(id -u)/to.tutti.node` shows `state = running`; (2) `kill -9` the node and see it announcing again within 10 s; (3) a job running `git ls-remote` on a private repository succeeds without a prompt. Verified in [087](087-wrap-up-todos.md) on the signed-in Mac on 2026-12-22.
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
