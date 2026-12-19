# 014 — Agent profiles and CLI probe

**Status:** Open · **Type:** Slice · **Journey:** J05 · **Effort:** 3 days

Epic: [009 — Jobs on a single node](009-epic-single-node-jobs.md)

## Goal

The node knows which agent CLIs are installed, where, and at which version, and builds their arguments safely without a shell.

## Requirements

Restore or rewrite these in `docs/specs/` (definition of done step 1). Their source text is in the original specs at commit `cb87488` (`git show cb87488:docs/specs/L2.md`).

- L2-025 — Agent profiles and CLI resolution (AC1-AC4)

## Design

- Detailed design to write: `docs/detailed-designs/agents/agent-profiles/README.md`

## Depends on

- [006 — Local durable storage and node identity](006-local-storage-and-identity.md)

## Scope

- Profiles with executable, argument template (`{prompt}`, `{model}`, `{workspace}`), default model and timeout; `claude` built in.
- Executable resolution order: configuration, environment variable, `PATH`.
- Probe with `--version` and an 8 s timeout; result exposed on `GET /api/node`.

## Out of scope

- Editing profiles in the UI (slice 052).

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-025 AC1-AC4 (AC4 asserts `; rm -rf ~` arrives as one literal argument).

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
