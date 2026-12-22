# 233 — Capture notes and inspect embedded snapshots

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let users organize time-stamped entries into sections and pages and open the snapshots they contain.

## Requirements

- [L2-233 — Workspace notebook](../specs/L2.md#l2-233-workspace-notebook)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=cV1HsdiiYwwEkvu37o4uxu) · [All states](../mocks/pages/notebook/default.html) · [Catalog](../design-system/components/notebook-view.html) · [Detailed design](../detailed-designs/web-ui/notebook/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [218](218-cupola-browse.md), [220](220-cupola-time.md)
- Distinct behaviours to review and implement where missing — [notebook-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/notebook/notebook-view.component.ts), [notebook-embed](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/notebook/snapshot/notebook-embed.component.ts).

## Acceptance criteria

1. Support section and page management, entry creation, edit, cancel, deletion, keyboard actions, snapshot labels and expansion. Accept storage and change notifications from the host.
2. Check remote updates, failed saves, cancelled edits and missing snapshots. Verify that text stays safe and a snapshot retains its capture time when live data changes.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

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

Stream C only. No application route changes. The [public fixture](../../frontend/projects/components/src/lib/notebook-view/notebook-view.spec.ts) failed on the missing export before implementation. The mock groups alternate states as in Magic Patterns. The component shows one state at a time, hides impossible moves and formats capture times as full UTC instants. Host storage uses increasing revisions. A conflict leaves note text available to copy until cancellation.
