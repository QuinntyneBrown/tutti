# 421 — Release the Mac deployment lock after installation

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 1 day

## Goal

Let the next update start as soon as the previous installer and health check finish.

## Requirements

- [L2-058](../specs/L2.md) — Local installation, AC13

## Design

- [Detailed design](../detailed-designs/service/macos/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, installer only
- [x] 4. HTML mocks match the design (UI) — N/A, installer only
- [x] 5. Design system updated (UI) — N/A, installer only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

At 00:35 UTC on 30 December the Mac still served 0.1.327 while M5 served 0.1.329. lsof showed Roslyn's VBCSCompiler carrying descriptor 9 for deploy.flock for over eleven minutes. Both pending deploy shells were blocked acquiring the same lock. The installer test checks that descriptor 9 is closed on both paths while the parent still excludes competitors. Keep the existing lock file and version check.
