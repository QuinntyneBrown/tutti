# 170 — Save the Software Development workflow template

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Save a reusable Software Development template on the local Tutti node. A future run should take a project from repository creation through one implementation job per planned issue.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Workflow templates
- [L2-093](../specs/L2.md#l2-093-jobs-from-workflow-tasks) — Jobs from workflow tasks
- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Workflow parameters

## Design

- [Workflow templates](../detailed-designs/workflows/workflow-templates/README.md)
- [Workflow parameters](../detailed-designs/workflows/workflow-parameters/README.md)
- [Generated jobs](../detailed-designs/workflows/generated-jobs/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md).

- [x] 1. Requirements — N/A, existing template functionality
- [x] 2. Journeys — N/A, existing J24
- [x] 3. Magic Patterns — N/A, no UI changes
- [x] 4. HTML mocks — N/A, no UI changes
- [x] 5. Design system — N/A, no UI changes
- [x] 6. Detailed design — N/A, configuration only
- [x] 7. Verify saved template and preview in Playwright and run npm test. ATDD is N/A for local data.
- [x] 8. Update issue status and push to main. Requirement and journey statuses are unchanged.

## Notes

Use Playwright CLI on https://tutti.local. Leave the template unrun. Reuse the display name for the Magic Patterns project. Join design, documentation and tooling before planning. The planning job generates implementation jobs.

[Software Development](https://tutti.local/workflows/new?template=824ddf00-eef0-4fc6-a61d-0f63e6b56972) is stored on the originating node. The Git commit tracks the work. It does not install the template on other nodes.

Playwright CLI reopened the saved template, compared each of 11 prompts and all predecessor sets, and verified automatic queuing on job 11. The preview substituted a sample display name, repository name and brief. Cancelled before launch. No GitHub or Magic Patterns resources were created.

The existing dialog accepts literal defaults only. Leave repo-name and completeProjectBrief at AUTO to request Prompt API generation in job 1. The browser reported the API unavailable during setup. The prompt specifies a deterministic snake_case name and a locally drafted brief as fallbacks. The brief lives in the repository so parallel jobs can share it. The generator has a 20-task batch limit and must report remaining work.

Both full npm test runs passed tooling, Angular and Playwright. The first had a late-subscriber output failure and the second a JSON output failure. All 631 acceptance tests and the other enabled .NET tests passed on rerun with DOTNET_PROCESSOR_COUNT=4 npm test -- .NET. No product or test code changed.

On 2026-12-21, corrected all four template references in jobs 1, 6 and 8 to `QuinntyneBrown/bozza`. Reopened the saved template in Playwright and compared its full definition with the expected changes. All other fields matched. No run started.
