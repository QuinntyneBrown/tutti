# 017 — Redact credentials from output and logs

**Status:** Open · **Type:** Slice · **Journey:** J08 · **Effort:** 2.5 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

Tokens, keys and secret environment values never appear in stored output, streamed output, results, ledger events or logs.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local (AC1-AC2)

## Design

- Detailed design to write: `docs/detailed-designs/agents/redaction/README.md`

## Depends on

- [016 — Run the agent with a local worker](016-local-worker-runs-agent.md)

## Scope

- Redaction filter for known token formats and values of secret-looking environment variables, applied before output is stored, streamed or summarised.
- Log enricher that applies the same filter.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-048 AC1-AC2.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no visible change
- [x] 4. HTML mocks match the design (UI) — N/A: no visible change
- [x] 5. Design system updated (UI) — N/A: no visible change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`
