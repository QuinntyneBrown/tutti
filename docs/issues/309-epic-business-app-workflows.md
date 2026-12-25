# 309 — Epic: Run business app journeys as workflows

**Status:** Completed · **Type:** Epic · **Journey:** J24 · **Effort:** 20 days

## Goal

Tutti can run the everyday journeys of a business app as workflows, with the owner making the decisions. The first app is a photography studio with 21 photographer journeys, listed in [316](316-studio-journey-templates.md).

## What stopped this

Found by reading the code and requirements at `034f8a29` (0.1.235), before the work began.

| Need | Before | Slice |
| --- | --- | --- |
| Something happens in another app | Only the owner can start a workflow, by hand or on a schedule | [310](310-start-workflow-from-client.md) |
| A step needs a decision | A pause offers only Continue | [311](311-decide-at-a-pause.md) |
| A step needs an earlier step's files | It gets text results only | [312](312-pass-files-between-steps.md) |
| The files are large | Published files stop at 32 MiB per job | [313](313-local-folders-for-jobs.md) |
| A step must sign in to the app | No way to give one job a credential | [314](314-named-sign-ins-for-jobs.md) |
| A step must operate the app | Tutti cannot connect or check tool servers | [315](315-tool-servers-for-jobs.md) |
| The owner wants to run a journey | No shared workflow covers one | [316](316-studio-journey-templates.md) |

Already in place: workflows with dependencies ([164](164-epic-workflows.md)), pauses with email ([273](273-workflow-pause.md)), schedules ([182](182-scheduled-work.md)), published files ([179](179-job-artifacts.md)) and unattended recovery ([291](291-epic-unattended-workflows.md)).

## Slices, in suggested order

- [x] [310 — Start a saved workflow from a client program or the command line](310-start-workflow-from-client.md) — 3 days
- [x] [311 — Approve, send back or answer at a workflow pause](311-decide-at-a-pause.md) — 3 days
- [x] [312 — Give a step the files published by earlier steps](312-pass-files-between-steps.md) — 2 days
- [x] [313 — Let a job use a chosen folder on its computer](313-local-folders-for-jobs.md) — 3 days
- [x] [314 — Give chosen jobs a named sign-in](314-named-sign-ins-for-jobs.md) — 3 days
- [x] [315 — Connect tool servers to chosen jobs](315-tool-servers-for-jobs.md) — 3 days
- [x] [316 — Share workflows for the 21 photographer journeys](316-studio-journey-templates.md) — 3 days

## Done when

All slices are complete, [J24](../journeys.md) is updated and [316](316-studio-journey-templates.md) records a result for each of the 21 journeys.

## Result

Closed on 25 December 2026. Each of the 21 journeys passed once against a test studio ([results](316-studio-journey-templates.md#runs-against-a-test-studio)). Not shown there: real photo storage, RAW files, large shoots and the real AI.

## Notes

The owner asked for issues that close the gaps found when checking whether workflows could handle the 21 journeys.

310 to 314 can be worked in parallel. 315 needs the sign-ins from 314, and 316 needs all of them.

Choosing photos, setting prices, publishing and permanently deleting stay with the owner. Unfinished features in the studio app, and any tool server it offers, belong in the studio's repository.
