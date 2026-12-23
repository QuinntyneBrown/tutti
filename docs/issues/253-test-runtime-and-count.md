# 253 — Run one fifth of tests before each push in under two minutes on lower-powered machines

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 3 days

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
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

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

## AC2 verification on M5

On 22 December 2026, three consecutive runs of `npm.cmd test` at the repository root passed all 371 selected cases in under 120 seconds each. A PowerShell stopwatch measured wall time from invocation through exit, including setup and builds.

| Run | Build outputs at start | Cases passed | Wall time |
| --- | --- | ---: | ---: |
| 1 | Clean | 371 | 76.491 s |
| 2 | Retained from run 1 | 371 | 54.320 s |
| 3 | Retained from run 2 | 371 | 56.122 s |

- **Host** M5, Snapdragon X X1E80100 at 3.40 GHz (12 cores), 16 GiB RAM, Windows 11 Home ARM64 (10.0.26200).
- **Tools** Node.js 22.23.2, npm 11.19.1, .NET SDK 10.0.405, .NET runtime 10.0.16 and Playwright 1.66.1.
- **Tested commit** `a5fbafd7180ee2c0ac5dd96c8493707c6022b26d`
- **Tutti job** `c435256a-5621-4442-9eb1-13927bbd86c5`

Before timing, we installed frontend dependencies with `npm.cmd ci --prefix frontend`, restored the .NET packages and installed Chromium with the frontend Playwright CLI. Run 1 kept the installed dependencies and package caches. It started without .NET `bin` or `obj` directories, Angular's `.angular` cache, frontend `dist` or previous test results.

An earlier clean attempt exited 1 after 120.253 s with 368 cases passing. One agent priority check and two artifact checks timed out in Playwright. We cleared the build outputs and restarted the three-run sequence without changing the tests or timeouts.
