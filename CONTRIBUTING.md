# Contributing to Tutti

Thank you for your interest in contributing. This guide explains how work is
planned, built and shipped in this repository.

## Code of conduct

This project follows the [code of conduct](CODE_OF_CONDUCT.md).

## Tracking work

All work is tracked as numbered Markdown issues in [`docs/issues/`](docs/issues/README.md).
Do not use GitHub Issues. Create a new issue from
[`docs/issues/TEMPLATE.md`](docs/issues/TEMPLATE.md) and browse issues with
`npm run issues`.

## Definition of done

Every issue that changes software must meet the
[definition of done](docs/definition-of-done.md), in order:

1. Update the requirements in [`docs/specs/`](docs/specs/), then the [journeys](docs/journeys.md).
2. For UI work, confirm the Magic Patterns designs, then the HTML mocks in
   [`docs/mocks/`](docs/mocks/), then the [design system](docs/design-system/).
3. Write the detailed design in [`docs/detailed-designs/`](docs/detailed-designs/).
4. Implement with ATDD, starting from a failing acceptance test.

## Coding conventions

- Angular components: one folder per component with separate `.ts`, `.html` and `.scss` files.
- CSS class names follow BEM and use the design tokens; no utility-class frameworks.
- The specs decide behaviour; the Magic Patterns design system decides look and layout.

## Testing

Run the full suite before every push:

```bash
npm test
```

The design system (`docs/design-system/`) has no unit tests.

## Committing

There are no branches or pull requests. When an issue meets its definition of
done, commit with a message that starts with the issue number (for example
`077: health and metrics`) and push directly to `main`.

## License

By contributing, you agree that your contributions are licensed under the
[MIT License](LICENSE).
