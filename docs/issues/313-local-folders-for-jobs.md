# 313 — Let a job use a chosen folder on its computer

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

A job can work on large files already on a computer, such as a shoot of 1,000 JPEG and RAW photos, without copying them through Tutti.

## Requirements

- [L2-288](../specs/L2.md#l2-288-local-folders-for-jobs) — Local folders for jobs
- [L2-096](../specs/L2.md#l2-096-publish-and-retain-job-artifacts) — Publish and retain job artifacts
- [L2-098](../specs/L2.md#l2-098-upload-and-download-workflows) — Upload and download workflows
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-048](../specs/L2.md#l2-048-secrets-and-credentials-stay-local) — Secrets and credentials stay local

## Design

- [Job access](../detailed-designs/agents/job-access/README.md)

## Acceptance criteria

1. In Settings, the owner of a computer names a folder and chooses read only, or read and write. Nothing is shared by default.
2. A job or workflow step asks for a folder by name. Only computers that offer that name can take it, and Tutti says plainly when none can.
3. The agent gets the folder's path for that job. The path never appears in the ledger, a peer, an export or a client's answer. Only the name does.
4. Tutti refuses a missing folder, a drive root, its own data folder and a link that leads outside the folder. A folder that disappears fails the job before the agent starts.
5. One writing job uses a folder at a time. Reading jobs can share it.
6. Removing the folder in Settings stops new jobs from using it.
7. Settings and the detailed design say honestly what read only means for agents that run without a sandbox. If it cannot be enforced on a platform, say so and do not offer it there.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — [Business app workflows · 309](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=bxubt9FttUzqhBHyx4bvKa)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A, the pages use existing components and tokens
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).

What the code does today, read at `034f8a29` (0.1.235):

- Published files are capped at 32 MiB per job and mesh transfers at 16 MiB, which is less than one batch of camera RAW files.
- Agents run unrestricted by rule ([285](285-always-unrestricted-agent-launch.md)), so a prompt can name any path today. Nothing matches the job to the computer that has the files.
