# 263 — Make automatic lease expiry optional and disabled by default

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

Keep a network outage from spending attempts or failing work by default. Let operators opt into automatic recovery and choose the silence interval.

## Requirements

- [L2-025 AC12–13](../specs/L2.md#l2-025-lease-and-job-heartbeat) — optional lease expiry

## Design

[Lease, heartbeat and requeue](../detailed-designs/lifecycle/lease/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — startup configuration only. Magic Patterns design confirmed (UI)
- [x] 4. N/A — startup configuration only. HTML mocks match the design (UI)
- [x] 5. N/A — startup configuration only. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

Steps 3–5 are N/A because this is a node startup setting with no screen changes. Keep the five-second heartbeat and all existing observer and attempt safeguards.
