# Tutti

## Issue tracking

Track all work as numbered Markdown issues in [`docs/issues/`](docs/issues/README.md), browsed with the Issues Viewer (`npm run issues`). Do not use GitHub Issues. Create new issues from [`docs/issues/TEMPLATE.md`](docs/issues/TEMPLATE.md).

## Branching and pushing

There are no pull requests. When an issue meets its definition of done, commit and push directly to `main`. Do not create branches or open pull requests.

## Definition of done

Every issue in `docs/issues/` that changes software must meet the [definition of done](docs/definition-of-done.md) in order. Update the requirements, then the journeys. For UI work, confirm the Magic Patterns designs, then the HTML mocks, then the design system. Then write the detailed design. Implement with ATDD, starting from a failing acceptance test.

## Testing rules

- Run `npm test` before every push.
- The design system (`docs/design-system/`) does not follow TDD and has no unit tests.
