# 302 — Finish running jobs before an upgrade restarts the node

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 2 days

## Goal

Committing to Tutti or installing an update no longer interrupts hours of agent work.

## Requirements

- [L2-279](../specs/L2.md#l2-279-updates-wait-for-running-jobs) — Updates wait for running jobs
- [L2-058](../specs/L2.md#l2-058-local-install-at-httpstuttilocal) — Local install at https://tutti.local
- [L2-041](../specs/L2.md#l2-041-background-service-lifecycle) — Background service lifecycle

## Design

- [Service lifecycle](../detailed-designs/service/lifecycle/README.md)
- [macOS service](../detailed-designs/service/macos/README.md)

## Acceptance criteria

1. Given jobs are running, when an automatic deployment is ready, then stop claiming new work, let those jobs finish and then restart.
2. Given peers are available, then they keep taking queued work during the drain.
3. Several commits during one drain produce one restart, on the newest commit.
4. The wait has a configurable limit. When it ends, keep the old version running and try again later. Never kill the jobs.
5. `--force` deploys now, as today. The app shows that an update is waiting and for which jobs.
6. Cover macOS, Windows and Linux.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing banner, inline message and link
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).

What the code does today, read at `484e950` (0.1.215):

- Every commit, merge or rebase on `main` runs `scripts/deploy-local`, which unloads the node whether or not it is busy. `ServiceOptions.StopGrace` is 30 s, and `install.sh` force-kills the process after 45 s.
- The job is requeued without using an attempt, but its agent’s progress is lost. When Tutti’s own issues run on that Mac, one job’s push can lead to another job being interrupted on the next pull. `TUTTI_NO_DEPLOY=1` protects only commits made inside publication jobs.

## Result

Shipped as [L2-279](../specs/L2.md#l2-279-updates-wait-for-running-jobs).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), states update-waiting and settings-update.
- `tests/drain.test.mjs` runs the real scripts against stubbed system tools, and the PowerShell wait against PowerShell 7 on Linux. No real Mac or Windows upgrade was made here, and the staged copy in `install.ps1` was only parsed, not run.
- **The first upgrade to this version still restarts at once**, because the version being replaced doesn't know the request.
