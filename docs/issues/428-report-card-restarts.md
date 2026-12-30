# 428 — Restart workflows from report cards

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Cancel or restart individual jobs and run a repair on the initiating computer before replaying the original workflow.

## Requirements

- [L2-336](../specs/L2.md#l2-336-report-card-restarts) — Report card restarts

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=oUjBB9L25hVkqnph69P6CJ) · [Restart mock](../mocks/pages/report-cards/restart.html)
- [Detailed design](../detailed-designs/workflows/report-cards/README.md)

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

Extends [427](427-workflow-report-cards.md). Example message: “create issues and implement fixes for A B C in tutti”.

Use **Cancel job** on active work or **Restart job** on eligible cancelled or failed steps. **Restart** opens the whole-workflow confirmation. Blank text performs a clean replay. A Tutti repair targets QuinntyneBrown/tutti on main and requires verified publication, then a newer running coordinator. The version watcher or an operator installs the update. No automatic timeout releases unfinished repairs.

The initial API tests returned 404 and both browser tests lacked controls. Coverage includes a remote stop acknowledgement, duplicate requests, original parameter bindings, failed and cancelled repairs, paired access, and a simulated upgrade across a real node restart. Local failure reporting reuses the worker's idempotent filing operation if publication races issue creation. All checklist steps apply.
