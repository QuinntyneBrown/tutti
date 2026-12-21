# 177 — Create and run Family Day Planning

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Find family events, concerts, movies and activities near a supplied postal code on a given date. Return sourced JSON for the requested local day.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Save and launch a template
- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Supply date and location

## Design

- [Workflow parameters](../detailed-designs/workflows/workflow-parameters/README.md)

## Definition of done

- [x] 1. Requirements — N/A, existing template features
- [x] 2. Journeys — N/A, existing J24
- [x] 3. Magic Patterns — N/A, no UI changes
- [x] 4. HTML mocks — N/A, no UI changes
- [x] 5. Design system — N/A, no UI changes
- [x] 6. Detailed design — N/A, local configuration
- [x] 7. Verify template defaults, execution, sources and parsed JSON
- [x] 8. Record results and push main

## Notes

Keep the household postal code and generated data out of Git.

Saved [Family Day Planning](https://tutti.local/workflows/new?template=35016e04-a50d-4775-b483-a722191c25c8) on the local node. A single job searches, consolidates listings and validates its own file, avoiding truncation through predecessor summaries. Date defaults to today in the destination time zone. PostalCode uses the requested local default because parameter names disallow spaces. Playwright verified defaults and independent substitutions in a second preview, cancelled before launch.

The job should write the same JSON to family-day.json and the text output after Tutti's completion line. Check the returned output with a separate parser, compare both copies, and verify dates, fields, URLs, times and uniqueness by venue and title.

The [December 21 run](https://tutti.local/workflows/791a37ef-ea92-4bd4-8ae6-318ec969c09c) succeeded. A separate parser verified the job result matched the JSON file, with 25 unique listings, 8 events, 2 concerts, 10 film and venue combinations and 5 activities. Verified sample venue and program listings independently and saved five additional findings in a separate local copy. Listing coverage and availability can change. All npm test suites passed with integration tests enabled. Fourteen Windows-only tests were skipped on macOS.
