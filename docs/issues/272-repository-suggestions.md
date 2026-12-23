# 272 — Suggest GitHub repositories by owner

**Status:** Completed · **Type:** Slice · **Journey:** J07 · **Effort:** 2 days

## Goal

Choose a GitHub repository by name in New job and workflow cards. Change the suggested owner in Settings.

## Requirements

- [L2-256](../specs/L2.md#l2-256-github-repository-suggestions) — GitHub repository suggestions

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=g1zzof9TCULQUBhMT6NAf6)
- [States](../mocks/components/repository-suggestions.html) and [forms](../design-system/patterns/forms.html)

- [Detailed design](../detailed-designs/web-ui/repository-suggestions/README.md)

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

Default to QuinntyneBrown. Keep manual entry for other hosts. The owner lookup uses the GitHub CLI signed in on the node. The list stays in memory for five minutes.
