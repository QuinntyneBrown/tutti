# 052 — Node settings drawer

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 4 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

The owner edits this computer's name, slots, accepting state, kinds, labels and agent profiles, re-checks the agent, reveals the join code, rotates the secret and leaves the factory from one drawer.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-040](../specs/L2.md#l2-040-settings-drawer) — Settings drawer (AC1-AC4)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/settings-drawer/README.md`](../detailed-designs/web-ui/settings-drawer/README.md) (written when the UI was built ahead; the backend is [Node settings API and capabilities](../detailed-designs/scheduling/node-settings/README.md))
- Mocks: `docs/mocks/dialogs/node-settings`

## Depends on

- [047 — Node settings API and capabilities](047-node-settings-and-capabilities.md)
- [048 — Owner consent to accept jobs](048-owner-consent.md)
- [039 — Join codes and joining a factory](039-join-codes-and-joining.md)
- [041 — Leave a factory](041-leave-factory.md)
- [042 — Rotate the factory secret](042-rotate-factory-secret.md)

## Scope

- Drawer in default, invalid, busy and failed states; unsaved edits survive real-time updates.
- Masked join code revealed for 60 s.
- Update L2-040 to the drawer design.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-040 AC1-AC4.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-040 Status line.
- [x] 2. Journeys updated at start — J05; now 100%.
- [x] 3. Magic Patterns design confirmed (UI) — Factory screen `SettingsDrawer` in Tutti Peer Network Branding.
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/dialogs/node-settings` (default, invalid, busy, failed).
- [x] 5. Design system updated (UI) — N/A: no new components; the drawer composes `@tutti/components`.
- [x] 6. Detailed design written — settings-drawer design updated: load failure, Members from peers, 409 rotate, 404 leave, AC1.
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `NodeSettingsTests.A_new_name_reaches_peers_within_three_seconds` (AC1, failed with the rename disabled); `settings-drawer.spec.ts` members, load failure and 409 rotate failed first.
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: the UI is built ahead of the backend, to the Magic Patterns design (see `docs/detailed-designs/web-ui/settings-drawer/`). It calls the endpoints from the spec and shows the failed state while they answer 404. This slice completes when its backend dependencies land and the 404 fallback is removed.
- 2026-12-19: completed against the served endpoints. The 404 "can't yet" copy and the defaults fallback are gone; a failed load keeps Save disabled; Members counts this computer and its peers; a 409 from rotate asks for a new join code; a 404 from leave means the computer already left.
