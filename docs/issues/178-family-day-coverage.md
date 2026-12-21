# 178 — Check Family Day Planning for missing outings

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Expand the saved Family Day Planning template to cover local programs, nearby events, live music, movies and seasonal activities. Reconcile known listings with fresh evidence and explain any gaps in the JSON.

## Requirements

- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Dependencies and explicit job outcomes
- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Update the existing template
- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Reuse date and location inputs

## Design

- [Run workflow](../detailed-designs/workflows/run-workflow/README.md)
- [Workflow parameters](../detailed-designs/workflows/workflow-parameters/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. Requirements — N/A, existing workflow features
- [x] 2. Journeys — N/A, existing J24
- [x] 3. Magic Patterns — N/A, no Tutti UI changes
- [x] 4. HTML mocks — N/A, no Tutti UI changes
- [x] 5. Design system — N/A, no component changes
- [x] 6. Detailed design — N/A, local template configuration
- [x] 7. Verify the updated template, run it, compare against the review and audit, and run npm test
- [x] 8. Record the results, close the issue and push main

## Notes

[Issue 177](177-family-day-planning.md) produced 25 listings. Five more were added during review. Searching independent schedules found another 47 listings and four leads. Keep household inputs, run data and results out of Git.

The [local template](https://tutti.local/workflows/new?template=35016e04-a50d-4775-b483-a722191c25c8) resolves the region at run time and searches eight areas in separate jobs. It checks public event calendars, venue directories, individual branches and dated ticket pages. The prompts contain no fixed venues, source domains, municipalities or event dates. Users can change the date, postal code, ages, interests, nearby radius and day-trip radius, or disable day trips. Prior listings are optional input to the final job. Playwright reopened the saved template and verified the full graph and prompt substitutions with the original defaults and two other sets of inputs.

An earlier run reconciled all 81 reviewed and audited entries. It returned 260 listings, 36 uncertain candidates and 216 exclusions. A separate check matched all 38 film, venue and language combinations and their start times at four sampled cinemas. The first unseeded pass found 23 of 25 examples across its research jobs, counting restricted, uncertain and unavailable activities. Two missing activities exposed gaps in broad museum and indoor sports searches. The updated prompts require dedicated searches by activity, synonyms and a coverage table. Venue menus count when they name an activity. A mention of a park alone does not establish that its rink is open.

That unseeded run correctly failed at aggregation. Its 340,850-byte draft exceeded the inline limit and branch checks remained unresolved. The template now uses [job artifacts](179-job-artifacts.md) for each full document and a short answer for large results. A separate local review job validated and published the independent 92-entry reconciliation and the 25-activity comparison. Its first attempt could not read a loopback source and failed explicitly. The successful attempt used an input file placed in its own workspace. Both downloads matched the expected JSON from the job and run pages.

In the next [unseeded run](https://tutti.local/workflows/ddf16c92-1f86-498e-9448-179140aead0d), all ten jobs succeeded using revision 6. The activity searches found the two earlier gaps. The performances search missed a seasonal concert and the later shows in a club with multiple rooms. An indoor sports search stopped after finding one nearby operator. An image-only holiday timetable also left one venue's hours unresolved. The seasonal search recovered the concert. The research files matched 23 of 25 examples.

The [last job](https://tutti.local/jobs/ab21d836-c572-422e-9a30-34a9c8b7f5c7) published 496,254 bytes of JSON. At the final check it listed 273 activities, events, concerts and film choices, 153 restricted records, 182 uncertain and 548 excluded. A separate parser verified 1,156 unique IDs, source links, times, all eight coverage reports and no duplicate sessions. Playwright downloaded identical bytes from the job and workflow pages and checked that anonymous requests failed.

The output matched 21 specific examples across all sections. Thirteen were current choices, four were uncertain, three were excluded and one was restricted. Two activity names were lost when the research jobs summarized the venues. Coverage remains partial. The report identifies two exhibit entries and three uncertain film starts that could not be matched individually. Seat availability, admission and opening hours still need checking.

Separate public web searches using place names, activity descriptions and dates returned leads for all 25 examples without using their venue or event names. Nine selected sources appeared after the first three links. These checks measure discovery. They do not establish availability. The live workflow and the independent checks have separate counts.

Revision 7 of the [shared workflow](https://github.com/QuinntyneBrown/tutti/blob/main/docs/workflows/family-day-planning.workflow.json) checks cities independently, searches for multiple operators, follows branch menus, reads full calendars across rooms and later sets, and checks rendered timetables when available. Revision 8 also preserves specific activity names in the instructions for each handoff and the final comparison. It separates cinema admission rules from seat availability. Playwright compared all ten prompts on the deployed node with four sets of inputs, including 92 prior records. It checked the length warning and confirmed that cancelling left no launch values in a downloaded copy. The local template keeps its postal code default. The later prompts were verified in previews and targeted checks. Issues 178 and 181 link to the repository because the hosted Issues Viewer does not serve workflow files. The completed run kept its original definition.

The full `npm test` suite passed with integration tests enabled. Fourteen Windows-only tests were skipped on macOS. After one schema test failed, all 13 schema checks passed five times in isolation and the full suite passed on rerun.
