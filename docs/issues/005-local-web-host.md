# 005 — Serve the UI and API on loopback

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 2 days

Epic: [003 — Node foundation (walking skeleton)](003-epic-node-foundation.md)

## Goal

Opening `http://localhost:7700/` loads the Angular app from the node, deep links load the app, and the port is not reachable from the LAN.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-042](../specs/L2.md#l2-042-local-web-host) — Local web host (AC1-AC3)

## Design

- [Detailed design](../detailed-designs/node-host/local-web-host/README.md)

## Depends on

- [004 — Scaffold the node solution and test harness](004-scaffold-node-solution.md)

## Scope

- Kestrel bound to `127.0.0.1` and `[::1]` only, port 7700, overridable by `Tutti:Web:Port`.
- Static Angular build with SPA fallback for non-`/api` paths; `/api/*` unknown routes stay `404`.
- Clear start-up failure when the port is in use and no override is set; URL written to the log.

## Out of scope

- Tray or menu-bar entry (slice 072).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-042 AC1: connection to the LAN address is refused.
- L2-042 AC2: `/jobs/<id>` returns the app shell.
- L2-042 AC3: port conflict behaviour.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- L2-042 AC3 was reworded: `Tutti:Web:Port` sets the port (default 7700), and a port in use fails start-up with exit code 1 and a message naming the setting. The original text used the setting only as a fallback when 7700 was busy.
- Checked by hand: `/` and `/jobs/abc` return the app shell, `/api/nope` is 404, and `http://10.0.0.73:7700/` is refused.
