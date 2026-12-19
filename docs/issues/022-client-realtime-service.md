# 022 — Client real-time service and stores

**Status:** Open · **Type:** Slice · **Journey:** J09 · **Effort:** 3 days

Epic: [019 — Factory page and real-time UI](019-epic-factory-page.md)

## Goal

Each browser tab keeps one event stream, batches bursts, reconnects with backoff, and reloads only the stores whose scopes changed, without touching unsaved drafts.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-034](../specs/L2.md#l2-034-client-real-time-service) — Client real-time service (AC1-AC3)

## Design

- Detailed design to write: `docs/detailed-designs/web-ui/realtime-client/README.md`

## Depends on

- [020 — Angular shell, tokens and theming](020-angular-shell-and-tokens.md)
- [021 — Real-time event stream](021-realtime-event-stream.md)
- [012 — Query jobs and job history](012-query-jobs.md)

## Scope

- `RealtimeEventsService` with 50 ms batching and 1-30 s backoff; reconnect on `online`.
- Signal-based `JobsStore`, `NodeStore` and later `PeersStore` that reload on their scopes.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-034 AC1-AC3 with a fake `EventSource`.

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
