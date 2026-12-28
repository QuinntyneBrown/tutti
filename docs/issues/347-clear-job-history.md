# 347 — Clear job history from Settings

**Status:** Completed · **Type:** Slice · **Journey:** J17 · **Effort:** 3 days

## Goal

Let an owner permanently remove previous jobs from the database without resetting Tutti or losing active work.

## Requirements

- [L2-310](../specs/L2.md#l2-310-clear-job-history)

## Design

- [Magic Patterns · Settings dialog](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=hbU1bvPMrczXZmKfsVNRJT)
- [Mocks](../mocks/dialogs/clear-history/default.html) and [design](../detailed-designs/ledger/clear-history/README.md)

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

Keep deletion separate from routine changes to retention.

The clear applies to all paired computers on sync, including private history on each computer. Upgrade all peers to support the new ledger events. Files outside the database and separate workflow records remain.
