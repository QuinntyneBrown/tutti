# 253 — Run one fifth of tests before each push in under two minutes on lower-powered machines

**Status:** Open · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

## Goal

Before each push, run **20% of the current tests** in **less than 120 seconds** on lower-powered machines. Keep the remaining 80% available on demand.

## Requirements

- [L2-253](../specs/L2.md#l2-253-pre-push-test-budget) — pre-push test selection and runtime
- [L2-057](../specs/L2.md#l2-057-test-seams) — test isolation and simulated time

## Design

[Run tests](../detailed-designs/tooling/run-tests/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — test infrastructure only. Magic Patterns design confirmed (UI)
- [x] 4. N/A — test infrastructure only. HTML mocks match the design (UI)
- [x] 5. N/A — test infrastructure only. Design system updated (UI)
- [x] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

### Acceptance criteria

- Inventory the cases the existing root `npm test` runs before changing its defaults. Count each parameterized case individually and exclude already skipped cases. Record the baseline by suite.
- Make `npm test` run one fifth of that baseline, rounded to the nearest whole case. Use a repeatable selection covering critical workflows across tooling, backend, Angular and browser tests. Report selected and total counts. A selected test failure must block the push.
- Retain all existing tests. Document a separate command to run the full suite on demand, including the other four fifths. Verify that the pre-push workflow never invokes the full suite automatically.
- With dependencies installed, time root `npm test` from invocation to exit, including setup and builds. Each of three consecutive successful runs must finish in **under 120 seconds** on representative lower-powered hardware, starting with M5. Include one run with clean build outputs and record hardware, OS and individual timings.

### Baseline

On 22 December 2026 the Mac took 3m03s overall, including 1m22s for 792 backend acceptance tests. Two M5 runs took 3m50s and 3m49s for that suite alone. Both failed. Profile real-time waits first, including the gateway test that waits about a minute for HTTP 502. Consider simulated time for retries.

[Issue 252](252-integration-test-skips.md) separately tracks manual execution of two intermittent tests.

## Selection

At `803b878`, the automated Mac run passed 1,856 cases. The [runner](../../scripts/test.mjs) selects the nearest fifth and checks the actual pass count. Use `npm run test:full` for all automated checks and `npm run test:manual` for the two mesh diagnostics.

| Suite | Baseline | Before push |
| --- | ---: | ---: |
| Tooling | 124 | 13 |
| .NET unit | 37 | 37 |
| .NET acceptance | 790 | 77 |
| Benchmarks | 3 | 0 |
| Angular | 718 | 226 |
| Browser | 184 | 18 |
| Total | 1,856 | 371 |
