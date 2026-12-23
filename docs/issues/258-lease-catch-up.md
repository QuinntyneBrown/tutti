# 258 — Reset lease catch-up grace after a second disconnect

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0.5 day

## Goal

Give a returning observer five continuous seconds to receive missing heartbeats before it can expire a silent worker’s lease.

## Requirements

- [L2-025 AC9](../specs/L2.md) — Repeated disconnects

## Design

- [Detailed design](../detailed-designs/lifecycle/lease/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed — N/A for backend lease timing.
- [x] 4. HTML mocks match the design — N/A for backend lease timing.
- [x] 5. Design system updated — N/A for backend lease timing.
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

A peer can disconnect and announce again between two lease checks. The observer may then count contact before the break and spend an attempt too early.

PeerTable now remembers when uninterrupted contact began. LeaseMonitor restarts catch-up when it observes a new period of contact. The lease, heartbeat and polling intervals stay unchanged.

Both acceptance cases initially requeued after only four seconds of renewed contact. With the fix, a leave or failed delivery followed by an announcement keeps the job running at four seconds. A normal refresh preserves progress and the observer requeues once at five seconds. Validation covers LeaseTests and the repository pre-push suite.
