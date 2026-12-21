# 162 — Remove redundant captions across Tutti

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 1 day

## Goal

Remove the scheduling explanation from New job and similar captions that repeat headings or labels throughout Tutti. Keep actionable guidance, status and warnings.

## Requirements

- [L2-089](../specs/L2.md#l2-089-concise-interface-copy) — Concise interface copy

## Design

- Magic Patterns · [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK), [Welcome](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=xjQMd3mssuSXWvXk3n6HDh), [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy), [Network](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qYW9eiR8ZHu4Qpq2VDmAL5)
- [New job mock](../mocks/dialogs/new-job/default.html) and [dialog pattern](../design-system/components/dialog.html)
- [Detailed design](../detailed-designs/web-ui/design-system-and-shell/README.md)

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

Review New job, onboarding, Settings, Clients and Network. Preserve accessible names, errors and consequences of sensitive actions.
