# 551 — Pass on the end of a failure

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

The next attempt of a job knows what would repair the last one, instead of running into the same problem again.

## Requirements

- [L2-358](../specs/L2.md#l2-358-pass-on-the-end-of-a-failure) — Pass on the end of a failure

## Design

- [Continue useful work](../detailed-designs/workflows/attempt-recovery/README.md#l2-350--continue-useful-work)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated (L1-032 already covers it)
- [x] 2. Journeys updated at start
- [x] 3. N/A (worker only) — Magic Patterns design confirmed (UI)
- [x] 4. N/A (worker only) — HTML mocks match the design (UI)
- [x] 5. N/A (worker only) — Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The next attempt got only the first 1,000 characters of the last failure. In this computer's ledger, 21 of 27 attempts that ended with a reported blocker had a longer report and no evaluation findings to make up for it. The one that was read in full ended with the folder and the setting that would have removed the blocker.

`AutomaticRetryTests` expected the text after 1,000 characters to be missing. It now expects that text to be there.
