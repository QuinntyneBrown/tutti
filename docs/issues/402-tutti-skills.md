# 402 — Copy Tutti workflow skills

**Status:** Completed · **Type:** Slice · **Journey:** n/a · **Effort:** 0.1 days

## Goal

Make the tutti and tutti-local skills available to agents and Claude in this repository.

## Requirements

Preserve both skill directories from quinntyne at fd8b000, including the shared workflow guide and Python runner.

## Design

Keep the source layout under both `.agents/skills` and `.claude/skills`.

## Definition of done

Steps 1–6 of the [definition of done](../definition-of-done.md) and application acceptance tests are N/A because this copies existing agent tools without changing Tutti behaviour or UI.

- [x] 7. Compare all four directories with the source, check Python syntax and run npm test.
- [x] 8. Record the import and publish to main.

## Notes

The copies are independent of the source checkout.
