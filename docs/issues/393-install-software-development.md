# 393 — Install the Software Development workflow template

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

Every installation opens with the bundled Software Development workflow ready to use. Updates retain local edits as a separate copy.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) AC6

## Design

[Bundled definition](../workflows/software-development.workflow.json) · [Original template](170-software-development-template.md)

- [Detailed design](../detailed-designs/workflows/workflow-templates/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A because installation reuses the existing template list.
- [x] 4. HTML mocks match the design — N/A because installation reuses the existing template list.
- [x] 5. Design system updated — N/A because installation reuses the existing template list.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Installation populates the existing template list without changing screens, controls or interactions.
