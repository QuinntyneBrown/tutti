# 048 — Owner consent to accept jobs

**Status:** Completed · **Type:** Slice · **Journey:** J06 · **Effort:** 2.5 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

A newly joined computer accepts no work until its owner turns accepting on and confirms that peers will run agents with their local credentials.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-049](../specs/L2.md#l2-049-owner-consent-to-run-work) — Owner consent to run work (AC1-AC3)

## Design

- Detailed design: [`docs/detailed-designs/scheduling/owner-consent/README.md`](../detailed-designs/scheduling/owner-consent/README.md)
- Magic Patterns: Tutti App design, `AcceptJobsDialog` (default and busy)
- Mocks: `docs/mocks/dialogs/accept-jobs`

## Depends on

- [047 — Node settings API and capabilities](047-node-settings-and-capabilities.md)
- [023 — Job board](023-job-board.md)

## Scope

- `accepting: false` by default; first-time consent recorded.
- Accept-jobs dialog in default and busy states, opened from the computers strip and settings.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-049 AC1-AC3.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — the AcceptJobsDialog (default, busy) is the design; the dialog was built on `@tutti/components` during the cut-over
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/dialogs/accept-jobs` (default, busy) already match; no change
- [x] 5. Design system updated (UI) — `dialog` and `consent-list` already cover it; nothing new
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: completed. Acceptance tests: `backend/tests/Tutti.Acceptance/OwnerConsentTests.cs` (AC1: a joined node claims nothing until `accepting: true`, which records `consentedAt`; a node on its own still runs its own jobs; AC3: the agent's start info has no shell, verb or user name) and `settings-drawer.spec.ts` (AC2: consent dialog, Not now, failure, and the busy state). The AC3 test passed on first run: the runner already met it, and the test now guards it.
- Scope said the dialog also opens from the computers strip, but the Magic Patterns design and the mocks open it only from the Settings drawer (`opens_from: node-settings`); the computers panel (051) has no accept control, so nothing was added there.
- `PresenceTests` and `NodeSettingsTests` that run jobs on factory members now turn accepting on first, as an owner would.
