# 073 — Linux systemd user unit

**Status:** Open · **Type:** Slice · **Journey:** J16 · **Effort:** 2 days

Epic: [070 — Node service and installation](070-epic-node-service.md)

## Goal

`systemctl --user is-active tutti-node` prints `active`, and the node restarts after a crash.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-028 — Run in the user's session (AC2-AC3)
- L2-038 — Background service lifecycle (AC1)

## Design

- Detailed design to write: `docs/detailed-designs/service/linux/README.md`

## Depends on

- [071 — Service lifecycle: single instance and graceful stop](071-service-lifecycle.md)

## Scope

- Unit file with `Restart=always`, install and uninstall script.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- Unit file tests; manual check recorded.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
