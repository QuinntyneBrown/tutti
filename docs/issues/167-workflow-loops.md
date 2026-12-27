# 167 — Repeat work on a natural-language interval

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

Epic [164 — Workflows](164-epic-workflows.md)

## Goal

Add a loop card with a prompt and an interval. Show the browser’s interpretation before starting, and let the owner stop future runs.

## Requirements

- [L2-092](../specs/L2.md#l2-092-workflow-loops) — Workflow loops

## Design

- [Magic Patterns · Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [Loop](../mocks/pages/workflows/loop.html), [Interval error](../mocks/pages/workflows/loop-invalid.html), [Active loops](../mocks/pages/workflows-page/schedules.html), [Run](../mocks/pages/workflows/loop-active.html)
- [Cards](../design-system/components/card.html), [Forms](../design-system/patterns/forms.html)
- [Detailed design](../detailed-designs/workflows/workflow-loops/README.md)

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

Prefer the on-device Prompt API. Never schedule an unresolved interval. Depends on [165](165-visual-workflows.md).

The Repeat control covers three scopes. The default repeats the loop and its downstream jobs. An owner can instead repeat the prompt alone or the full workflow. Intervals are elapsed durations. The browser shows the exact duration and source before a run. An existing draft uses the saved duration until it changes.

Verified with an isolated node, test agent and accelerated clock. The three-card run completed, a two-card repeat followed while the browser tab was closed, and stopping from the phone layout kept the next deadline from creating jobs. Prompt API responses were simulated in automated checks. The browser check used the local fallback.
