# 093 — Marketing site

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 2 days

## Goal

A public marketing page for Tutti, built as a new Angular application project at `frontend/projects/marketing`. It explains what Tutti is: a peer network of computers that run agent jobs together. It also points visitors to download and install it. The look and layout come from the Magic Patterns design, and the page uses the same design system as the app.

## Scope

- New Angular **application** project `marketing` in the `frontend/` workspace (`frontend/projects/marketing`). Register it in `frontend/angular.json` with `build`, `serve` and `test` targets, and add `npm` scripts in `frontend/package.json` (`start:marketing`, `build:marketing`).
- **Design:** the Magic Patterns file **Tutti Peer Network Branding**. Add a Marketing design there in the Tutti App (Factory) style, using the Tutti Logo lockup. Sections: hero, how it works, features, install/download call to action, footer. Magic Patterns decides the look and layout.
- **Same design system:** build the page from `@tutti/components` (`frontend/projects/components`) and the shared tokens (`projects/components/src/styles/tutti.scss`), with light and dark themes and the theme toggle. Any new presentational component (for example a hero, a feature grid or a site footer) goes into the components library and `docs/design-system/components/`, not into the marketing app.
- Frontend conventions: each component gets its own folder with separate `.ts`, `.html` and `.scss` files. Class names are BEM on the design tokens. No Tailwind or other utility classes: translate the Magic Patterns Tailwind into BEM.
- Responsive from mobile to desktop, keyboard accessible, WCAG 2.2 AA contrast, with a skip link.
- The build output stays separate from the node's `wwwroot` (for example `frontend/dist/marketing`). The marketing site deploys separately from the app.

## Out of scope

- **No ATDD** for the marketing site. It needs no acceptance tests written before the implementation.
- Product behaviour, backend and node changes.
- A `test` target for the `marketing` project: it has no tests.

## Requirements

- N/A: a marketing page, not product behaviour.

## Design

- Magic Patterns: *Tutti Peer Network Branding*, design **Tutti Site**, screen **Landing**.
- [Detailed design](../detailed-designs/web-ui/marketing-site/README.md)
- [Design system: Marketing parts](../design-system/components/marketing-parts.html)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — N/A, marketing page, not product behaviour
- [x] 2. Journeys updated at start — N/A, not a user journey in the app
- [x] 3. Magic Patterns design confirmed (UI): the existing *Tutti Site* design, Landing screen, in *Tutti Peer Network Branding*
- [x] 4. HTML mocks match the design (UI) — N/A, the design system page shows the parts; the page is not part of the app's mocks
- [x] 5. Design system updated (UI): Marketing parts page, and six components added to `@tutti/components`
- [x] 6. Detailed design written: project layout, behaviour, build and deploy
- [x] 7. Acceptance tests: N/A, no ATDD for the marketing site. `ng build marketing` succeeds and `npm test` stays green
- [x] 8. This issue's status updated; merged to `main`

## Notes

- The Magic Patterns design is the source of truth for look and layout. The specs don't cover the marketing page.
