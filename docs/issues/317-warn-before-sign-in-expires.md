# 317 — Warn before an agent's sign-in expires

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

The owner signs an agent in before a night's run, not in the middle of it.

## Requirements

- To be added (L2-NNN)
- [L2-271](../specs/L2.md#l2-271-usage-limits-and-sign-in) — Usage limits and sign-in
- [L2-106](../specs/L2.md#l2-106-detect-expired-agent-sign-in-before-claiming-work) — Detect expired agent sign-in before claiming work

## Design

- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md) — to be updated

## Acceptance criteria

1. Where an agent's own command says when its sign-in ends, Settings shows it for each computer.
2. When the owner starts a run and a sign-in on a computer that can take its jobs has ended, or ends within 24 hours, the editor says so first. The run can still start.
3. An agent that is signed out during a run is an event of the run, so the owner can get an email about it.
4. Where an agent doesn't say when its sign-in ends, Tutti says nothing about it. It never reads or stores the credentials.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI)
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Found by [307](307-unattended-soak-test.md): in the simulated night, a sign-in is the only thing left that needs the owner.
- First check what `claude`, `codex`, `copilot` and `agy` report about their sign-in. If none tells when it ends, only criterion 3 is left.
