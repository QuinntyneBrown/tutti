# 525 — Guide agent setup in Settings

**Status:** Completed · **Type:** Slice · **Journey:** J05 · **Effort:** 3 days

## Goal

Show what Tutti found and what to do next. Verify the result on demand without changing priority, account configuration or consent.

## Requirements

- [L2-352 — Guided agent setup](../specs/L2.md#l2-352-guided-agent-setup)

- [L2-040 — Settings](../specs/L2.md#l2-040-settings-drawer)
- [L2-106 — Agent readiness](../specs/L2.md#l2-106-detect-expired-agent-sign-in-before-claiming-work)

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=ozJPfk5k4z13QtRpHChYxA)
- [Responsive setup states](../mocks/dialogs/node-settings/agent-setup.html) show alternate results below the four examples in place of the design preview selector.
- [Settings parts](../design-system/components/settings-parts.html#agent-setup)
- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md#guided-setup)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Part of [524 — Guided agent onboarding](524-agent-onboarding.md). Account setup stays in the agent. Tutti has no sign-in.
