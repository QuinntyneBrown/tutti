# 275 — Guide workflow runs with a configurable wizard

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Keep the fast run form and offer a guided alternative for workflows with many inputs. Authors can tailor each question and its help. Owners can ask the browser for explanations and suggestions, then check their answers before starting work.

## Requirements

- [L2-259](../specs/L2.md#l2-259-workflow-run-wizard) — Workflow run wizard
- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Workflow parameters
- [L2-095](../specs/L2.md#l2-095-long-workflow-inputs) — Long workflow inputs
- [L2-254](../specs/L2.md#l2-254-template-steps) — Template steps

## Design

- [Magic Patterns · Workflow run wizard](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qq1x7mtqjCYqXcxdYVqyzL) in Tutti App
- [Editor](../mocks/dialogs/workflow-wizard/editor.html), [authoring](../mocks/dialogs/workflow-wizard/configure.html), [question](../mocks/dialogs/workflow-wizard/default.html), [suggestion](../mocks/dialogs/workflow-wizard/suggestion.html) and [review](../mocks/dialogs/workflow-wizard/review.html)
- [Guided form pattern](../design-system/patterns/forms.html#workflow-wizard) and [icons](../design-system/foundations/iconography.html#set)
- [Detailed design](../detailed-designs/workflows/workflow-wizard/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Builds on [169](169-workflow-parameters.md), [171](171-workflow-text-editor.md) and [269](269-template-steps.md). Existing parameterized templates benefit without setup. Keep author guidance separate from run answers and job prompts.

The 32 wizard mocks simulate browser and node responses with state links. The existing long-text editor, scheduling fields and run confirmation retain their existing designs. The phone footer uses 44 px touch targets. Checked 384 layouts from 320 to 1280 px, including both themes. Reviewed 192 screenshots.

All 17 wizard scenarios passed in Chromium, Firefox and WebKit. The tests use a controlled browser model for suggestions, errors, downloads and cancellation. A production build connected to an isolated node verified the four example files, a saved template, a pause-only launch and Use as draft. Legacy templates kept their defaults.
