# 220 — Display live and fixed time with clocks and timers

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 2 days

## Goal

Give dashboard users a consistent time range and clear elapsed or remaining time.

## Requirements

- [L2-220 — Dashboard time](../specs/L2.md#l2-220-dashboard-time)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Dashboard time design and diagrams](../detailed-designs/web-ui/dashboard-time/README.md)
- [Magic Patterns time windows, clocks and timers](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=c6Z7kswibjVQ5o9QLzKGHR) · [All states mock](../mocks/pages/dashboard-time/default.html) · [Catalog pattern](../design-system/patterns/dashboard-time.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [081](081-frontend-angular-workspace.md) and [083](083-align-with-magic-patterns.md), both completed.
- Distinct behaviours to review and implement where missing — [conductor](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/conductor/conductor.component.ts), [clock-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/time/clock-view.component.ts), [timer-view](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/time/timer-view.component.ts).

## Acceptance criteria

1. Implement the time conductor, fixed bounds, live clock, configured time display and timer controls using a host-supplied time source.
2. Use a controlled clock to verify start, pause, stop, restart and transitions between fixed and live time. Dispose of ticks when removed.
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

Stream C adds no application route. The [acceptance fixture](../../frontend/projects/components/src/lib/time-conductor/dashboard-time.spec.ts) first failed on missing public exports. It covers live and fixed bounds, invalid input, time formats, subscription disposal and both timer directions. The mock shows all states together as in Magic Patterns.

Checked the built package with pointer, Tab, arrow keys and Space in reduced-motion Chromium at 320, 390, 768, 1280 and 2560 px in both themes. The mock coverage and token contrast checks passed.
