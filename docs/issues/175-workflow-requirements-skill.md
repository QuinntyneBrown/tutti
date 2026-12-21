# 175 — Require /engineering-requirements in Software Development

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 0.5 days

## Goal

Job 4 must use /engineering-requirements for traceable L1 and L2 specifications. Report a blocker if the skill or required input is unavailable.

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

The original requirements card omitted the mandatory skill. Playwright confirmed the revised card retains its dependency on job 1. The full saved definition matched the expected edit on reload.

### Job 4 instructions before the shared repository rules

> Use the /engineering-requirements skill to write the requirements. Read and follow the target repository’s .agents/skills/engineering-requirements/SKILL.md or its .claude/skills equivalent. Read docs/project-brief.md. Create or update docs/specs/L1.md and docs/specs/L2.md. Write numbered high-level product requirements and detailed engineering requirements with measurable acceptance criteria for all capabilities, accessibility, error handling and nonfunctional constraints. Record assumptions and initial implementation status. Verify coverage against the brief, trace every L2 to an L1, and check every L1 has L2 coverage. If the skill, brief or verification is unavailable, report failure with the specific blocker.

All suites passed with TUTTI_INTEGRATION=1 npm test, including 636 acceptance tests, 12 integration tests and 149 browser tests. The tooling suite skipped 14 Windows-only tests on macOS.
