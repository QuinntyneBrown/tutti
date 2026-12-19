# Definition of done

This applies to every issue in [docs/issues](issues/README.md) that changes software: features, bug fixes, refactors and infrastructure. An issue is done only when every step that applies is complete, in this order. Steps 3 to 5 apply to changes people can see. Skip them only for changes with no visible effect, and say why in the issue.

## 1. Specify before solving

Use the [engineering-requirements](../.claude/skills/engineering-requirements/SKILL.md) skill to add or update the L1 and L2 requirements in [docs/specs](specs/L1.md) before any design or code. Each L2 requirement has acceptance criteria and a status.

## 2. Update the journeys

Update [journeys.md](journeys.md) when work starts. Add or change the journey, and recalculate its effort and completion percentage. Update it again when the work is finished.

## 3. Confirm the design in Magic Patterns (UI changes)

Nothing starts until every affected screen, dialog and state has a design in Magic Patterns. If a design is missing, create it in Magic Patterns first and link it in the issue.

## 4. Write HTML mocks that match the design (UI changes)

Use the [writing-html-mocks](../.claude/skills/writing-html-mocks/SKILL.md) skill to add or update the mocks in [docs/mocks](mocks/README.md) for every state, in both themes, at phone and desktop widths. The mocks must match the Magic Patterns design. Record any intentional difference in the issue.

## 5. Update the design system (UI changes)

Use the [extracting-design-systems](../.claude/skills/extracting-design-systems/SKILL.md) skill to extract any new or changed component, button, token or pattern into [docs/design-system](design-system/README.md).

## 6. Write the detailed design

Use the [writing-software-design-documents](../.claude/skills/writing-software-design-documents/SKILL.md) skill to add or update the feature's design in [docs/detailed-designs](detailed-designs/), with its diagrams, before implementation.

## 7. Implement incrementally with ATDD

Use the [implementing-incrementally](../.claude/skills/implementing-incrementally/SKILL.md) skill, with acceptance test-driven development, in thin slices. Each slice follows these steps:

1. Write an acceptance test that fails, taken from an L2 acceptance criterion.
2. Watch it fail for the expected reason.
3. Write the least code that makes it pass, then refactor.
4. Run `npm test` before pushing.

The design system is the exception: it has no unit tests.

## 8. Close the loop

- Set each requirement's status in [docs/specs/L2.md](specs/L2.md) to Implemented or Partial, with what is still missing.
- Bring [journeys.md](journeys.md) to its final effort and percentage.
- Set the issue's `**Status:**` to Completed and tick its definition of done checklist.
- Commit with the issue number in the message (for example `001: ...`) and push straight to `main`.
