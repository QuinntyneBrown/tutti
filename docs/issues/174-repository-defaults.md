# 174 — Default Software Development to public kebab-case repositories

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Default new GitHub repositories to public visibility. Resolve AUTO names in kebab-case consistently across the workflow while respecting explicit names and visibility choices.

## Requirements

- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Update a saved template
- [L2-094](../specs/L2.md#l2-094-workflow-parameters) — Preview defaults and overrides

## Design

- [Workflow parameters](../detailed-designs/workflows/workflow-parameters/README.md)

## Definition of done

- [x] 1. Requirements — N/A, existing parameter and template features
- [x] 2. Journeys — N/A, existing J24
- [x] 3. Magic Patterns — N/A, no UI changes
- [x] 4. HTML mocks — N/A, no UI changes
- [x] 5. Design system — N/A, no UI changes
- [x] 6. Detailed design — N/A, local template configuration only
- [x] 7. Verify saved defaults and overrides in Playwright and run npm test
- [x] 8. Close the issue and push main

## Notes

Update the [local template](https://tutti.local/workflows/new?template=824ddf00-eef0-4fc6-a61d-0f63e6b56972) from [170](170-software-development-template.md). Preserve bozza, the graph, generated tasks, checkout rules and existing repositories. With AUTO, Twirl & Learn should resolve to twirl-learn. Explicit repository names retain their spelling.

The saved workflow now has a shared `repoVisibility` parameter with default `public`. Job 1 accepts public or private, verifies visibility on GitHub and leaves existing repositories untouched. All eleven prompts use the following naming rule for AUTO. Split word boundaries, lowercase, replace runs of spaces, punctuation and underscores with a hyphen, then trim edge hyphens. Keep an explicit name unchanged.

Before editing, Playwright found no visibility parameter and all eleven jobs used snake_case. After saving, the reopened definition matched the expected changes exactly. Verified launch previews for Twirl & Learn with AUTO/public and My_CustomRepo/private, then cancelled. No run or repository was created. AUTO is resolved by the job at execution time. The template lives on this node, outside Git.

All suites passed with TUTTI_INTEGRATION=1 npm test. This included 636 acceptance, 12 integration and 149 browser tests. The tooling suite skipped 14 Windows-only tests on macOS.
