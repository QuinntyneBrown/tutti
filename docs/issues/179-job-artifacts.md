# 179 — Store and download job artifacts

**Status:** Completed · **Type:** Slice · **Journey:** J25 · **Effort:** 3 days

## Goal

Keep files a job publishes after its workspace goes away. Let authorized users download the same file from the producing job or from its workflow run, even if a different computer ran the job.

## Requirements

- [L2-096](../specs/L2.md#l2-096-publish-and-retain-job-artifacts) — Publish and retain job artifacts
- [L2-097](../specs/L2.md#l2-097-download-artifacts-from-a-job-or-workflow-run) — Authorized downloads

## Design

- [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) and [Workflows](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pJkJwdrt2zZ6zK8WGoorFB) in Tutti App, states beginning with `artifact`
- [Job mock](../mocks/pages/job/artifacts.html) and [run mock](../mocks/pages/workflows/artifacts.html)
- [Artifact lists](../design-system/patterns/data-tables-and-lists.html#artifacts)
- [Detailed design](../detailed-designs/jobs/job-artifacts/README.md)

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

The Family Day Planning workflow produces a JSON file. Today the only durable copy a user can retrieve is embedded in the job response. Preserve existing output and protect unpublished workspace files.

The design adds five states per page. Existing finished pages cover empty results. Underlines make job links evident in both themes. Playwright checked 80 mock layouts at 320, 360, 768 and 1280 px and 24 design system layouts. All 184 mocks, 96 design system pages and 156 contrast checks passed.

The agent publishes into a fresh directory for each run. Tutti saves bytes with job completion in one SQLite transaction and retains the descriptor in the replicated job index. Runs include files from generated tasks. A previous workflow's saved JSON object or array is available as `result.json`. Unpublished files and JSON printed only to the log stay out of the list.

The first acceptance tests failed because jobs had no publication directory and both list routes returned 404. Subsequent tests exposed a missing peer transfer, zero-byte reads, database error disclosure, a late cancellation race and rate-limit drops during concurrent downloads. The final tests check exact bytes, job and run membership, revocation, rollback, credential detection, unsafe links, Git exclusion, restart, compaction and removal when leaving the factory. Browser tests exercise keyboard and touch downloads, generated tasks, long names, both themes, empty lists and retries.

An additional test found that ordinary job details returned filenames before the dedicated list route checked access. The API now omits the internal file index from job responses, history, compacted snapshots, streams and callbacks. The test verifies the owner can still list files after compaction.

The production build passed. With integration tests enabled, `npm test` passed 104 tooling tests, 712 .NET tests, 657 Angular tests and 155 browser tests on macOS. Fourteen Windows-specific tests were skipped. After a transient loopback timeout the UDP checks passed in isolation, the integration suite passed four consecutive reruns and the complete suite passed twice.
