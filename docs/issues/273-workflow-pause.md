# 273 — Pause a workflow for owner action

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Add a Pause step with instructions and an optional email when a workflow needs attention. The owner can fix the issue and continue the same run without repeating completed work.

## Requirements

- [L2-257](../specs/L2.md#l2-257-workflow-pauses) — Workflow pauses
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows

## Design

- [Magic Patterns · Workflow pauses](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=kDDdmsrZtzFtYmLJfGFdY9) in Tutti App
- [Editor](../mocks/pages/workflow-pauses/default.html), [email setup](../mocks/pages/workflow-pauses/email-setup.html), [run](../mocks/pages/workflow-pauses/sent.html) and [delivery failure](../mocks/pages/workflow-pauses/failed.html)
- [Owner action pattern](../design-system/patterns/forms.html#workflow-pauses) and [icons](../design-system/foundations/iconography.html#set)
- [Detailed design](../detailed-designs/workflows/pause-workflow/README.md)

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

[Pause for Review](../workflows/pause-for-review.workflow.json) demonstrates the sequence. See [setup and use](../../README.md#pause-for-owner-action).

The originating computer persists pauses without occupying a worker. It checks for pending mail on startup and wakes delivery after committing a new action or retry. Email is off by default. Each computer can keep one owner account, using SMTP with STARTTLS and an app password.

The acceptance tests cover restart, failure, atomic release, duplicate requests, access controls, loops, schedules and delivery. The browser tests cover the editor, parallel actions, recovery, accessibility and both themes. Also verified the production UI with an isolated node and the real SMTP adapter against a local STARTTLS server. The wider browser suite now checks the Repository address combobox introduced in [272](272-repository-suggestions.md).

The 21 mock states retain the existing schedule switch alongside the Magic Patterns editor. The state links simulate mail and server responses. Reviewed 126 screenshots and checked 252 layouts from 320 to 1280 px in both themes.
