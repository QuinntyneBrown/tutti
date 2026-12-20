# 119 — tutti submit and tutti jobs

**Status:** Open · **Type:** Slice · **Journey:** J22 · **Effort:** 3 days

Epic: [118 — The tutti command](118-epic-tutti-command.md)

## Goal

After installing Tutti, a person runs `tutti submit "…"` in a terminal, with the token in `TUTTI_TOKEN`, and gets a job ID. `tutti jobs` lists their jobs.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-079](../specs/L2.md#l2-079-tutti-submit-and-tutti-jobs) — tutti submit and tutti jobs (AC1-AC9)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/cli/tutti-command/README.md`

## Depends on

- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)
- [101 — Give a job a time limit](101-job-time-limit.md)
- [102 — Choose a job's output format and read its output](102-output-format-and-read-output.md)
- [103 — Check JSON output against a schema before finishing](103-json-output-schema.md)
- [105 — One idempotency key, one job](105-one-key-one-job.md)
- [106 — Say plainly when no computer can take a job](106-no-computer-can-take-job.md)

## Scope

- The `tutti` program, proposed as a .NET console app, `backend/src/Tutti.Cli`, published self-contained with the node so it needs no runtime; the design confirms it. It has `submit`, `jobs`, `--help` and `--version`.
- The macOS, Linux and Windows installers put it on `PATH`, and uninstalling removes it.
- `TUTTI_TOKEN`, `TUTTI_URL` and `--url`; no argument for the token.
- An automatic idempotency key, sent again on a retry after a lost answer; the exit codes of L2-079.
- Tests against an in-process test node, with a proxy that drops an answer.

## Out of scope

- `wait`, `cancel`, `--cacert` and `follow`: [120](120-tutti-wait.md) to [123](123-tutti-follow.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-079 AC1**: Given `TUTTI_TOKEN` holds a valid token, when `tutti submit "Summarise the README"` runs, then it prints one job ID and exits 0, and the job's client is the token's name and its title is "Summarise the README".
- **L2-079 AC2**: Given `TUTTI_TOKEN` is not set, when any `tutti` command runs, then it prints "TUTTI_TOKEN is not set. Create a client in Tutti, under Clients & network, then export TUTTI_TOKEN=<token>." and exits 3; given a revoked token, then it prints "Tutti refused the token: <reason>" and exits 3.
- **L2-079 AC3**: Given `echo "Fix the flaky test" | tutti submit - --format json --schema result.json --time-limit 10m`, when it runs, then the job's prompt, `output.format`, `output.schema` and `timeLimitSeconds: 600` match the input.
- **L2-079 AC4**: Given the first answer to `tutti submit` is lost and it retries, when it finishes, then exactly one job exists.
- **L2-079 AC5**: Given no computer accepts jobs, when `tutti submit` runs, then it prints the job ID on standard output and "No computer can take this job. None is accepting jobs. …" on standard error, and exits 0.
- **L2-079 AC6**: Given the client sent 3 jobs, when `tutti jobs` runs, then it lists exactly those 3, newest first.
- **L2-079 AC7**: Given `tutti submit --token abc "x"`, when it runs, then it exits 2 and says that the token is read only from `TUTTI_TOKEN`.
- **L2-079 AC8**: Given a schema file that is not valid JSON, when `tutti submit --schema bad.json "x"` runs, then it names the problem in the file and exits 2 without calling Tutti.
- **L2-079 AC9**: Given a new terminal after the installer has run, when `tutti --version` runs, then it prints the version in `VERSION`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: terminal command, with no screens; its messages are specified in L2-079
- [x] 4. HTML mocks match the design (UI) — N/A: terminal command, with no screens; its messages are specified in L2-079
- [x] 5. Design system updated (UI) — N/A: terminal command, with no screens; its messages are specified in L2-079
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
