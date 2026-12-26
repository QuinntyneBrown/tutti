# 318 — Maximize the workflow graph to full screen

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

On a workflow's page, the owner can make the graph, with its blocks and lines, fill the whole screen, and return to the page as it was.

## Requirements

- [L2-292](../specs/L2.md#l2-292-maximize-the-workflow-graph) — Maximize the workflow graph
- [L2-267](../specs/L2.md#l2-267-full-screen-on-desktop) — Full screen on desktop

## Design

- [Full screen](../detailed-designs/web-ui/full-screen/README.md)
- Magic Patterns: [Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB), states `maximized` and `maximized-running`
- Mocks: [maximized](../mocks/pages/workflows/maximized.html), [maximized-running](../mocks/pages/workflows/maximized-running.html)
- Design system: [Maximizable](../design-system/components/maximizable.html)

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

- The owner's words: "user shall be able to maximize to fullscreen the window with the actual workflow (blocks and lines)", on the page of a run (`/workflows/:id`).
- The editor (`/workflows/new`) has the same graph, so it gets the button too.
- Only the graph and its bar are maximized. A step's details stay on the page: choose a step, then restore the graph to see them.
