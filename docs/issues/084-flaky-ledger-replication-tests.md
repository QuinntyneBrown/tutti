# 084 — Steady the ledger replication acceptance tests

**Status:** Completed · **Type:** Slice · **Journey:** N/A · **Effort:** 0.5 day

## Goal

`npm test` passes reliably. Two `LedgerReplicationTests` fail now and then when the whole .NET suite runs, and pass when run alone.

## Requirements

- No requirement changes; replication behaviour is already specified by the ledger slices (044, 045).

## Design

- No design change expected; the fix is in the test's timing or isolation, unless investigation shows a real race in replication.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — N/A, no real race: replication needs no node time at all
- [x] 2. Journeys updated at start — N/A
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI
- [x] 4. HTML mocks match the design (UI) — N/A, no UI
- [x] 5. Design system updated (UI) — N/A, no UI
- [x] 6. Detailed design written — N/A, the fix is in the test, not the product
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19, macOS: `A_job_with_a_large_prompt_replicates_as_a_transfer` failed once in a full `npm test` (276/277), then passed 5 of 5 runs of the class on its own. `A_peers_new_job_is_announced_on_the_local_event_stream` failed the same way earlier the same day. Both suggest a fixed wait that is too short when the whole suite loads the machine.
- First, decide whether this is a timing assumption in the test or a real race in replication: make it fail reliably (for example under CPU load, or by running the class many times in parallel).
- 2026-12-19, cause: a test timing assumption, not a replication race. `Drive` advances the fake clock 20 ms every ~2 ms of real time whether or not the nodes have finished their real work, so any real stall (a `PRAGMA synchronous = FULL` SQLite commit on a busy disk, a loaded CPU) is charged to node time about ten times over. Reproduced with 16 copies of the class run in parallel under 20 `yes` processes plus 8 `dd`+`sync` disk loops: 2 of 64 runs failed with 1080 ms and 1100 ms of node time after ~400 ms of real time. With the clock not advanced at all, every one of 64 runs under the same load replicated (transfer and event stream) with 0 ms of node time, so no protocol timer is involved.
- Fix: the measured steps of the class use `DriveSettled`, which waits up to 100 ms of real time for the work before each 20 ms clock step, so only time the protocol really waits on its own clock is counted. The 1 s assertions are unchanged. Under the same load, 384 runs: 0 failures, node time at most 80 ms (real stalls up to 1.4 s); 20 of 20 runs of the class passed under load.
- Other acceptance tests copy the same `Drive` and assert tight node-time budgets (e.g. `ClaimProtocolTests` < 1 s, `LeaveFactoryTests` ≤ 1 s); they carry the same latent risk and can adopt `DriveSettled` if they flake. Under the heavy load `SupersedeDuplicatesTests.The_later_of_two_concurrent_duplicates_is_superseded_and_only_one_runs` also failed once; it is a different test and not addressed here.
