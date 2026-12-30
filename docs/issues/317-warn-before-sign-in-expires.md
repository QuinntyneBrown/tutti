# 317 — Warn before an agent's sign-in expires

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 1 day

## Goal

The owner signs an agent in before a night's run, not in the middle of it.

## Requirements

- [L2-337](../specs/L2.md#l2-337-warn-before-an-agents-sign-in-expires) — Warn before an agent's sign-in expires
- [L2-271](../specs/L2.md#l2-271-usage-limits-and-sign-in) — Usage limits and sign-in
- [L2-106](../specs/L2.md#l2-106-detect-expired-agent-sign-in-before-claiming-work) — Detect expired agent sign-in before claiming work

## Design

- [Magic Patterns](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=oUjBB9L25hVkqnph69P6CJ) (reuses existing `tutti-agent-check`, `tutti-inline-message` and `tutti-button` components) · [Settings mock](../mocks/pages/settings/sign-in-expiry.html) · [Workflow warning mock](../mocks/pages/workflows/sign-in-warning.html)
- [Agent profiles](../detailed-designs/agents/agent-profiles/README.md#sign-in-expiry-warnings-l2-337)

## Acceptance criteria

1. Where an agent's own command says when its sign-in ends, Settings shows it for each computer.
2. When the owner starts a run and a sign-in on a computer that can take its jobs has ended, or ends within 24 hours, the editor says so first. The run can still start.
3. An agent that is signed out during a run is an event of the run, so the owner can get an email about it.
4. Where an agent doesn't say when its sign-in ends, Tutti says nothing about it. It never reads or stores the credentials.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — reuses existing Tutti Peer Network Branding components (`tutti-agent-check`, `tutti-inline-message`, `tutti-button`)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, no new component or token added
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Found by [307](307-unattended-soak-test.md): in the simulated night, a sign-in is the only thing left that needs the owner.
- Checked locally: `claude auth status` returns JSON containing `loginExpiresAt` (only `loggedIn` and `loginExpiresAt` are read; email/org/tokens are discarded). `codex login status`, `copilot`, and `agy` do not report an expiry timestamp, so Tutti says nothing about expiry for them.
