# 280 — Add workflows or jobs to workflows and templates

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Let owners compose a workflow or saved template from both jobs and other workflows (picked from saved templates or recent workflows), connect them in dependency order, bind their inputs and follow nested runs end to end.

## Requirements

- [L2-261](../specs/L2.md#l2-261-nested-workflows) — Nested workflows
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Workflow templates

## Design

- [Magic Patterns · Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB) (reuses the confirmed Workflows canvas, toolbar, inspector, dialog and card system in Tutti App)
- [Mocks](../mocks/pages/nested-workflows/default.html), [picker](../mocks/pages/nested-workflows/picker.html), [running](../mocks/pages/nested-workflows/running.html) and [form pattern](../design-system/patterns/forms.html#nested-workflows)
- [Detailed design](../detailed-designs/workflows/nested-workflows/README.md)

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

Workflows and templates share the same visual editor. Adding a workflow step embeds a self-contained snapshot of the chosen template or recent workflow definition (with optional source template ID for reference), keeping saved templates, runs, copies, schedules, loops and `.workflow.json` files portable and resilient to later template deletion.

Verification:
- **Mocks & design system:** 10 mock states under `docs/mocks/pages/nested-workflows/` and `#nested-workflows` in `docs/design-system/patterns/forms.html`; `check_mocks.py` (35 screens, 346 mocks, 0 errors, 0 warnings), `check_design_system.py` (126 pages, 0 errors, 0 warnings), `check_contrast.py` (158 passed, 0 failed), and 40 responsive layouts checked at 360/1280 px in light and dark themes.
- **Backend acceptance:** 5 new cases in `WorkflowNestedTests.cs` (dependency order, predecessor forwarding, restart durability, parameter binding, template/file round-trip, pauses, failures, multi-level cascades, depth/step bounds, `localOnly`/`requiredAgent` inheritance, readiness preview, loops, schedules) and all 115 workflow acceptance cases passed.
- **Frontend & browser:** 46 Angular workflow unit tests passed, 4 new Playwright cases in `workflow-nested.spec.ts` (including Axe WCAG AA and 320–1280 px layout checks) and all 66 workflow Playwright cases passed, production build + bundle check passed (`149.4 KB` initial compressed), and `npm test` passed (`371` of `1856` baseline cases).
