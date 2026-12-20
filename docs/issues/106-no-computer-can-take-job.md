# 106 — Say plainly when no computer can take a job

**Status:** Open · **Type:** Slice · **Journey:** J19 · **Effort:** 2.5 days

Epic: [100 — Client jobs API](100-epic-client-jobs-api.md)

## Goal

When no computer can take a job, the submit answer, the job and its page say why, in plain words, and the job waits until one can.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-069](../specs/L2.md#l2-069-say-plainly-when-no-computer-can-take-a-job) — Say plainly when no computer can take a job (AC1-AC7)
- [L2-022](../specs/L2.md#l2-022-capability-matching) — Capability matching: the same eligibility rule decides; `missingCapabilities` stays

## Design

- Detailed design, written at step 6: update to `docs/detailed-designs/scheduling/eligibility/README.md`
- Magic Patterns: the [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) screen, job `no-computer` (the warning and **Computer** "None can take it"), and the row's reason in the warning colour in the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) screen.

## Depends on

- [049 — Capability matching and eligibility](049-capability-matching.md)
- [047 — Node settings API and capabilities](047-node-settings-and-capabilities.md)
- [048 — Owner consent to accept jobs](048-owner-consent.md)
- [011 — Submit a job through the API](011-submit-a-job.md)
- [099 — The Jobs page and the job's page show each job's client](099-jobs-page-shows-client.md)

## Scope

- One check over this computer and the online peers (accepting, kinds, capabilities, agents, free slots) that gives the first reason that applies.
- `waiting` on the `202` answer and on `GET /api/jobs/{id}` while the job is `Queued`, worked out again on `peers` and `node` changes.
- The job's page: the warning and the **Computer** fact; the row's reason in the warning colour.

## Out of scope

- Refusing a job instead of queueing it.
- Naming in the message which computers came close, as the design's sample text does: the specs give the reason only.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-069 AC1**: Given every computer in the factory has Accept jobs off, when a job is submitted, then the `202` body has `waiting.reason` `no-computer-accepting` with its message, and the job is `Queued`.
- **L2-069 AC2**: Given no online computer has `os:linux`, when a job that requires it is submitted, then `waiting.reason` is `missing-capabilities`, and the message names `os:linux`.
- **L2-069 AC3**: Given the only accepting computer accepts only `review` jobs, when an `implement` job is submitted, then `waiting.reason` is `kind-not-accepted`.
- **L2-069 AC4**: Given one eligible computer whose only slot is in use, when a job is submitted, then `waiting.reason` is `all-busy`; when the slot frees and the job is claimed, then `GET /api/jobs/{id}` has no `waiting`.
- **L2-069 AC5**: Given an idle computer that can take the job is online, when the job is submitted, then the body has no `waiting`.
- **L2-069 AC6**: Given a job waiting with `no-computer-accepting`, when an owner turns Accept jobs on, then within 3 s `GET /api/jobs/{id}` no longer gives that reason.
- **L2-069 AC7**: Given a job waiting with `missing-capabilities` for `tool:xcode`, when its page is open, then it shows the warning "No computer can take this job. None has tool:xcode. …", and its **Computer** fact reads "None can take it".

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — designed in [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) and [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK); confirm it against the acceptance tests
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
