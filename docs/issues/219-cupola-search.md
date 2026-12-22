# 219 — Search objects and annotations from the workspace

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 2 days

## Goal

Let users distinguish matching objects from notes and open the intended result.

## Requirements

- [L2-114 — Workspace search](../specs/L2.md#l2-114-workspace-search)
- [L2-055 — Responsive layouts](../specs/L2.md#l2-055-responsive-layouts)
- [L2-056 — Accessibility](../specs/L2.md#l2-056-accessibility)

## Design

- [Tutti design system and app shell](../detailed-designs/web-ui/design-system-and-shell/README.md)
- [Tutti component catalog](../design-system/README.md#components) and [visual examples](../design-system/index.html)
- [Workspace search in Tutti Peer Network Branding](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=bHCMHaZxmjsGVeiZzkrBiQ) · [Object and annotation states](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=mdQNVGsqurxZV7thK8VyvB)
- [Seven HTML mock states](../mocks/pages/workspace-search/default.html) · [Search catalog and API](../design-system/components/workspace-search.html)
- [Detailed design and diagrams](../detailed-designs/web-ui/workspace-search/README.md)

## Source and dependencies

- [Epic 212 — Cupola components](212-epic-cupola-components.md) and [duplicate decisions](212-epic-cupola-components.md#existing-tutti-equivalents)
- Depends on — [081](081-frontend-angular-workspace.md) and [083](083-align-with-magic-patterns.md), both completed.
- Distinct behaviours to review and implement where missing — [grand-search](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/grand-search/grand-search.component.ts), [annotation-search-result](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/grand-search/annotation-search-result.component.ts), [object-search-result](https://github.com/QuinntyneBrown/Cupola/blob/4c71a132ce06a577c0d79ca5c5c055379eac6235/frontend/projects/cupola/src/app/shell/grand-search/object-search-result.component.ts).

## Acceptance criteria

1. Compose TextField in search mode and List for a cross-object search. Drive results from a host search provider. Show the matching text and active result in each result type. Keep a stale response from replacing newer results.
2. Exercise arrow navigation, Enter, pointer choice, blur and Escape. Demonstrate empty, pending, failed and no-match states and safe rendering of user text.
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

The [public library fixture](../../frontend/projects/components/src/lib/workspace-search/workspace-search.spec.ts) imports the component and its provider and result types. The fixture first failed on the missing exports. Its 11 cases cover the provider contract, cancellation, stale replies, navigation, selection, error handling and literal text.

The [Magic Patterns screen](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=mdQNVGsqurxZV7thK8VyvB) and the mocks show object and annotation selection, an empty field, a pending request, no matches, failure and dismissal. The browser supplies its own clear button on a focused search field. The static examples omit that browser control.

Checked the seven states in both themes at 320, 390, 768, 1280 and 2560 px. Built the library and exercised the built package in Chromium at those sizes with reduced motion, including keyboard and pointer selection, touch, active-row scrolling and long text. The existing job board filter and J09 remain unchanged.
