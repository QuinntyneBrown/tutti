# 067 — Mesh banners and the offline state

**Status:** Completed · **Type:** Slice · **Journey:** J15 · **Effort:** 2.5 days

Epic: [064 — Network resilience](064-epic-network-resilience.md)

## Goal

The page tells the user when it is looking for peers, back in sync, offline, seeing clock skew, out of date with the factory secret, or next to an incompatible peer.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-012](../specs/L2.md#l2-012-replay-protection) — Replay protection (AC3 UI part)
- [L2-007](../specs/L2.md#l2-007-rotate-the-factory-secret) — Rotate the factory secret (AC3 UI part)
- [L2-005](../specs/L2.md#l2-005-show-and-use-a-join-code) — Show and use a join code (AC4 UI part)

## Design

- Detailed design: [`docs/detailed-designs/web-ui/mesh-banners/README.md`](../detailed-designs/web-ui/mesh-banners/README.md)
- Magic Patterns: Tutti App design, Factory screen, `banner` states and the `isolated` state
- Mocks: `docs/mocks/notifications/mesh-banner`
- Mocks: `docs/mocks/pages/factory (offline state)`

## Depends on

- [051 — Computers strip](051-computers-strip.md)
- [042 — Rotate the factory secret](042-rotate-factory-secret.md)
- [030 — Replay protection and hybrid logical clock](030-replay-protection-and-hlc.md)

## Scope

- Banner component in info, success, warning, danger and persistent states; offline page state.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- One component test per banner trigger.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: completed. `MeshBanners` shows secret-changed, incompatible, clock-skew, looking, back-in-sync and secret-rotated banners on the library `tutti-banner`; `MeshStore` reads `GET /api/health` for the isolated state. Acceptance tests: `factory/mesh-banners/mesh-banners.spec.ts` (one per trigger plus the offline state), written first and failing with no banners; backend `RealtimeEventsTests.Factory_changes_are_announced` (new `FactoryChangeFeed` publishing the `factory` scope), failing before the feed existed.
- Intentional differences from Magic Patterns: the node does not serve the Wi-Fi name, so "on the network"; the clock-skew banner names the skewed peer and has no **How to fix** action; "Back in sync" has no count of job updates. The mocks and the design system (`banner`, `network-ring` isolated) already cover every state; no change there.
- The settings drawer now records its own rotation, so the secret-rotated banner only appears for rotations by other members.
