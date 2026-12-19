# 021 — Real-time event stream

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

`GET /api/events` tells connected UIs which scopes changed, within 250 ms, without leaking job content, and with bounded memory per subscriber.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-030 — Real-time event stream (AC1-AC5)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/realtime-event-stream/README.md`

## Depends on

- [007 — Protect the local API](007-protect-local-api.md)
- [010 — Ledger events and deterministic job state](010-ledger-events-and-job-state.md)

## Scope

- `IRealtimeNotifier` with per-subscriber bounded channel (64 newest).
- `ready`, `data-changed` with scopes, 20 s keep-alive, `401` without a session.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-030 AC1 (local change; peer change is re-run in slice 044), AC2-AC5.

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
