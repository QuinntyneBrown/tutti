# 384 — Stop automatic retries after an explicit Codex prompt refusal

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 1 day

## Goal

Keep the provider’s refusal and let the owner review it without resending the same prompt.

## Requirements

- [L2-270 AC8](../specs/L2.md#l2-270-automatic-retries)

## Design

- [Detailed design](../detailed-designs/lifecycle/retry/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A. No screens, controls or styles change.
- [x] 4. HTML mocks match the design — N/A. No screens, controls or styles change.
- [x] 5. Design system updated — N/A. No screens, controls or styles change.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Job 4414d1f0 ended with a repeated Codex policy diagnostic. It had a single attempt. The same error on a default three-attempt job would requeue unchanged input.
