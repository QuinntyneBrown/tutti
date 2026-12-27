# 322 — Say how long a run took, how far it is and why it stopped

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

The list of runs shows each run's duration, its finished jobs and why it waits or failed. The list of templates shows each template's last run. Part of [320](320-epic-clearer-workflows-page.md).

## Requirements

- [L2-294](../specs/L2.md) — Facts about each run in the list

## Design

- [Magic Patterns: Workflows page · 320](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nwPzdqd63G7hqkhCLBuazP)
- [Detailed design](../detailed-designs/web-ui/workflows-page/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

A run started before this change has no template recorded. It counts as a run of no template.
