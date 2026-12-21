# 176 — Extract the design system after HTML mocks

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Run /extracting-design-systems in a separate job after the HTML mocks succeed. Make planning wait for the verified design system so implementation jobs can use it.

## Requirements

- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Dependencies and job outcomes
- [L2-091](../specs/L2.md#l2-091-workflow-templates) — Edit and reuse the saved template

## Design

- [Workflow templates](../detailed-designs/workflows/workflow-templates/README.md)
- [Run workflow](../detailed-designs/workflows/run-workflow/README.md)

## Definition of done

- [x] 1. Requirements — N/A, existing template and dependency behavior
- [x] 2. Journeys — N/A, existing J24
- [x] 3. Magic Patterns — N/A, no UI changes
- [x] 4. HTML mocks — N/A, no UI changes
- [x] 5. Design system — N/A, no Tutti component changes
- [x] 6. Detailed design — N/A, local workflow configuration only
- [x] 7. Verify saved prompts and dependencies with Playwright and run npm test
- [x] 8. Close issue and push main

## Notes

Update the [Software Development template](https://tutti.local/workflows/new?template=824ddf00-eef0-4fc6-a61d-0f63e6b56972) from [170](170-software-development-template.md). The local node stores the definition. Leave existing runs unchanged.

The original workflow had no extraction card. The new design job inherits the HTML mock job’s project lookup, publication and checkout instructions. It depends on job 5. Job 10 now waits for jobs 5, 6, 8, 9 and 12, and links design-system references from UI issues. Job 11 still generates implementation jobs automatically after planning. Playwright verified these dependencies, all parameter substitutions and the full saved definition. Cancelled before launch.

### Job 12 instructions before the shared repository rules

> Run the /extracting-design-systems skill on the completed HTML mocks in docs/mocks/. Read and follow the target repository’s .agents/skills/extracting-design-systems/SKILL.md or its .claude/skills equivalent. Verify the published mock index, screens and assets are available before starting. Extract a browsable docs/design-system/ with index.html, README.md, foundations, light and dark tokens, DTCG tokens.json, component states, responsive examples, accessibility guidance and patterns. Run the skill’s check_design_system.py and check_contrast.py scripts and inspect the required pages in both themes at 360 and 1280 px. Fix errors and report the published paths and check results. If the skill or mocks are missing or checks cannot pass, report failure with the specific blocker.

All suites passed with TUTTI_INTEGRATION=1 npm test, including 636 acceptance tests, 12 integration tests and 149 browser tests. The tooling suite skipped 14 Windows-only tests on macOS.
