# 171 — Edit long workflow parameters with Gemini Nano

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

Draft a product brief locally with Gemini Nano, edit it in Monaco and review it before launching a workflow.

## Requirements

- [L2-095](../specs/L2.md#l2-095-long-workflow-inputs) — Long workflow inputs

## Design

- [Magic Patterns · Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB)
- [Run](../mocks/pages/workflows/parameters-run.html), [Open](../mocks/pages/workflows/brief-edit.html), [Download](../mocks/pages/workflows/brief-download.html), [Drafting](../mocks/pages/workflows/brief-busy.html), [Edit](../mocks/pages/workflows/brief-draft.html), [Failure](../mocks/pages/workflows/brief-error.html), [Manual](../mocks/pages/workflows/brief-unavailable.html), [Limit](../mocks/pages/workflows/brief-limit.html)
- [Long workflow inputs](../design-system/patterns/forms.html#long-inputs)
- [Detailed design](../detailed-designs/workflows/workflow-parameters/README.md)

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

Extend [169](169-workflow-parameters.md) for the Software Development template and other workflows.

The editor is available for every run parameter, including completeProjectBrief. It leaves the saved default intact. The browser tests exercise real Monaco with a simulated LanguageModel for successful generation, cancellation, download and failure. Chrome on this Mac reported the on-device service unavailable during verification. Manual editing works in that state.

The first two browser tests failed on the missing editor button. A separate regression test reproduced overlapping lines under the installed style policy. The build now adapts Monaco’s line positions and theme styles without relaxing the policy. The initial compressed bundle measured 137.3 KB.

All enabled suites passed with `DOTNET_PROCESSOR_COUNT=4 npm test`. There were 1,576 passes and 26 skips, including the opt-in integration suite. All 174 mocks and 156 contrast checks passed.
