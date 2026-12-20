# 049 — Capability matching and eligibility

**Status:** Completed · **Type:** Slice · **Journey:** J08 · **Effort:** 2.5 days

Epic: [043 — Replicated ledger and distributed scheduling](043-epic-distributed-scheduling.md)

## Goal

Only nodes that accept, have a free slot, have every required capability and a usable agent can take a job, and jobs no online node can run say why.

## Requirements

Update these in [L2](../specs/L2.md) (definition of done step 1): add a **Status:** line, and adapt the wording where the design has moved on.

- [L2-022](../specs/L2.md#l2-022-capability-matching) — Capability matching (AC1-AC2)
- [L2-037](../specs/L2.md#l2-037-new-job-dialog) — New job dialog (AC4)

## Design

- Detailed design: [`docs/detailed-designs/scheduling/eligibility/README.md`](../detailed-designs/scheduling/eligibility/README.md)
- Magic Patterns: Tutti App design, `NewJobDialog` (invalid: the gpu warning), job rows ("Needs os:macos") and `JobDetailDrawer` (queued job with `needs`, added in this slice)
- Mocks: `docs/mocks/dialogs/new-job/invalid`, `docs/mocks/dialogs/job-detail/unrunnable` (added)

## Depends on

- [047 — Node settings API and capabilities](047-node-settings-and-capabilities.md)

## Scope

- Eligibility function shared by scheduler and UI.
- "No online node can run this job" warning after 10 s; New job dialog warning per capability.

## Acceptance tests

Write each test first and watch it fail for the expected reason.

- L2-022 AC1-AC2; L2-037 AC4.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — the slice does have visible changes (the N/A was wrong): the New job warning and the "Needs" row note were in the design; the drawer warning for a queued job with `needs` was added to `JobDetailDrawer` in the Tutti App design
- [x] 4. HTML mocks match the design (UI) — added `dialogs/job-detail/unrunnable`; `new-job/invalid` and the factory rows already showed the rest
- [x] 5. Design system updated (UI) — nothing new: the warning `InlineMessage` and the form-field warning already exist
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-19: completed. Acceptance tests: `backend/tests/Tutti.Acceptance/CapabilityMatchingTests.cs` (AC1 on this node, `tool:git` for a repository, AC2 `missingCapabilities` and its clearing when a peer with the label comes online, own capabilities on `GET /api/node`), `job-view.spec.ts` (row note after 10 s), `job-detail.spec.ts` (drawer warning) and `new-job-dialog.spec.ts` (L2-037 AC4).
- Copy follows the design: "computer", not "node", in L2-022 AC2 and L2-037 AC4.
- Test support: `InstallFakeAgentAsync` now also puts a fake `git` on the fake `PATH`, since a node without git no longer takes repository jobs.
