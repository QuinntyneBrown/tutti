# 084 — Steady the ledger replication acceptance tests

**Status:** Open · **Claimed by:** stream B · **Type:** Slice · **Journey:** N/A · **Effort:** 0.5 day

## Goal

`npm test` passes reliably. Two `LedgerReplicationTests` fail now and then when the whole .NET suite runs, and pass when run alone.

## Requirements

- No requirement changes; replication behaviour is already specified by the ledger slices (044, 045).

## Design

- No design change expected; the fix is in the test's timing or isolation, unless investigation shows a real race in replication.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated — N/A unless a real race is found
- [ ] 2. Journeys updated at start — N/A
- [ ] 3. Magic Patterns design confirmed (UI) — N/A, no UI
- [ ] 4. HTML mocks match the design (UI) — N/A, no UI
- [ ] 5. Design system updated (UI) — N/A, no UI
- [ ] 6. Detailed design written — N/A unless a real race is found
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19, macOS: `A_job_with_a_large_prompt_replicates_as_a_transfer` failed once in a full `npm test` (276/277), then passed 5 of 5 runs of the class on its own. `A_peers_new_job_is_announced_on_the_local_event_stream` failed the same way earlier the same day. Both suggest a fixed wait that is too short when the whole suite loads the machine.
- First, decide whether this is a timing assumption in the test or a real race in replication: make it fail reliably (for example under CPU load, or by running the class many times in parallel).
