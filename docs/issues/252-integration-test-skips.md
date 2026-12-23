# 252 — Skip two intermittent acceptance tests during integration runs

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 1 day

## Goal

Keep intermittent job claiming and secret rotation failures from blocking integration runs. Keep both tests runnable for diagnosis.

## Requirements

- [L2-252](../specs/L2.md#l2-252-manual-mesh-diagnostics) — runner selection and failures

- [L2-050 AC1](../specs/L2.md#l2-050-latency-targets) — job claiming latency
- [L2-007 AC1](../specs/L2.md#l2-007-rotate-the-factory-secret) — factory secret rotation

## Design

[Run tests](../detailed-designs/tooling/run-tests/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — test runner only. Magic Patterns design confirmed (UI)
- [x] 4. N/A — test runner only. HTML mocks match the design (UI)
- [x] 5. N/A — test runner only. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

During automated integration runs through `npm test`, skip only these two methods in `Tutti.Acceptance` and report both skips with a link to this issue.

- [ClaimStaggerTests.A_new_job_draws_one_claim_intent_when_eight_nodes_are_free](../../backend/tests/Tutti.Acceptance/ClaimStaggerTests.cs)
- [RotateSecretTests.A_rotation_reaches_every_online_member_and_later_traffic_uses_the_new_key](../../backend/tests/Tutti.Acceptance/RotateSecretTests.cs)

Preserve all other test selection and failure handling. Verify that both methods still execute on demand from the repository root and return a failure exit code if an assertion fails. Document this occasional manual check alongside the integration instructions.

```sh
dotnet test backend/tests/Tutti.Acceptance --filter 'FullyQualifiedName~A_new_job_draws_one_claim_intent|FullyQualifiedName~A_rotation_reaches_every_online_member' --logger 'console;verbosity=normal'
```

During [issue 248](248-tutti-recovery-plan.md), M5 job `4ab6b470-032d-4b67-9688-e95cdb2802be` reported the claim failure twice and the rotation failure on the second run. Both passed together on the Mac. The cause remains unconfirmed.
