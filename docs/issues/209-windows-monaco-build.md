# 209 — Preserve multiline editor layout in Windows builds

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Owners can read successive lines in the workflow editor when the bundle was built on Windows. Keep the installed style policy intact.

## Requirements

- [L2-095 — Long workflow inputs](../specs/L2.md#l2-095-long-workflow-inputs)

## Design

- [Workflows in Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [Editor mock](../mocks/pages/workflows/brief-draft.html) and [long inputs](../design-system/patterns/forms.html#long-inputs)
- [Workflow parameters](../detailed-designs/workflows/workflow-parameters/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — existing Workflows brief editor states
- [x] 4. HTML mocks match the design (UI) — unchanged, 227 mocks validated
- [x] 5. Design system updated (UI) — existing long input pattern, 96 pages and 156 contrast checks passed
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing, with `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated, pushed to `main`

## Notes

The existing [171](171-workflow-text-editor.md) browser regression test failed during [207](207-windows-worker-crash-dialogs.md) and in three isolated repeats. The second line started 10 pixels above the first. The Windows bundle contained the theme nonce logic but lacked the layout helper.

## Verification

After rebuilding Monaco on Windows, the same browser test passed three times under the installed style policy. Checked the existing brief editor mock in both themes at 360 and 1280 pixels. The text wraps within the editor and the page has no horizontal overflow.
