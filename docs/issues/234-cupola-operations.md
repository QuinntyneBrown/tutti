# 234 — Inspect faults and monitor operational indicators

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Let operators inspect and act on faults and see the state of connected services.

## Requirements

- [L2-234 — Live fault list and operational indicators](../specs/L2.md#l2-234-live-fault-list-and-operational-indicators)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Fault list detailed design](../detailed-designs/web-ui/faults/README.md) · [HTML mock](../mocks/components/faults.html) · [Design system catalog](../design-system/components/faults.html)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [217](217-cupola-shell.md), [221](221-cupola-inspectors.md)
- Distinct behaviours to review and implement where missing — [fault-list](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/faults/fault-list/fault-list.component.ts).
- Existing equivalents or compositions to **skip** — [fault-inspector](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/faults/fault-inspector/fault-inspector.component.ts), [notification-area](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/operational/notification-area/notification-area.component.ts), [operator-status-indicator](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/operational/operator-status/operator-status-indicator.component.ts), [poll-question](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/operational/operator-status/poll-question.component.ts). See the epic for differences.

## Acceptance criteria

1. Add a live fault list with acknowledgement and shelving. Compose existing Table and DescriptionList for the rows and selected fault. Exercise permissions, pending, accepted and rejected actions without duplicate submissions.
2. Use the status strip for endpoint health, per-item save failures, frame rate and other distinct indicators. Show operator selection, setting a poll question and dismissing notices using existing controls. Document any gaps without extending them.
3. Follow the [epic rules](212-epic-cupola-components.md#rules-for-every-slice). Keep matching Tutti controls unchanged, even if Cupola offers more. Record any additional matches and behavioural differences in the epic. Verify existing consumers still work.
4. Exercise each new export through `@tutti/components` with a representative fixture. Link its Tutti catalog example, document the API and states, and verify keyboard access, narrow and wide layouts and both themes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — aligned with Tutti Peer Network Branding tokens, typography and surfaces
- [x] 4. HTML mocks match the design (UI) — [faults.html](../mocks/components/faults.html)
- [x] 5. Design system updated (UI) — [faults.html](../design-system/components/faults.html)
- [x] 6. Detailed design written — [faults/README.md](../detailed-designs/web-ui/faults/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green (`faults.spec.ts`, `tutti` 313/313, `components` 404/404, `ng build components` green)
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Track shared library work under Stream C. Review journey impact when implementing this slice.
