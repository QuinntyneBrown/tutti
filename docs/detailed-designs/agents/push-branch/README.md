# Push the job branch

## Overview

An implement job is only useful to the rest of the team once its commits leave the computer that made them. When a job asks for it, the node pushes the agent's new commits to a branch named after the job, using the user's own git credentials, and records the branch and head commit in the result so a reviewer, or the next pipeline stage, can find the work.

- **base commit** — the commit checked out when the workspace was prepared
- **job branch** — `tutti/<jobId>` on the job's repository remote (`origin`)

## Description

- **Base commit** — `JobWorkspaces.PrepareAsync` records `git rev-parse HEAD` after checkout in `PreparedWorkspace.BaseCommit`.
- **`JobWorkspaces.PushBranchAsync(jobId, path, baseCommit)`** (`backend/src/Tutti.Node/Workspaces/Workspaces.cs`) — reads HEAD; if it is still the base commit there is nothing to push. Otherwise it runs `git push origin HEAD:refs/heads/tutti/<jobId>` with prompts disabled and returns the branch and head commit, or `Branch push failed: <git's error>`. Only commits the agent made are pushed; uncommitted changes are left in the workspace.
- **Worker** — after an agent exits `0`, a job with `pushBranch: true` and a repository pushes its branch. Success writes `JobCompleted(Succeeded)` with `branch` and `headCommit`; a push failure writes `JobCompleted(Failed)` with the push error as summary and the unpushed head commit, so the work can still be found in the workspace for 24 h.
- **Tests** — acceptance tests script git through `FakeProcessRunner`; `PushBranchIntegrationTests` pushes a real commit to a local bare repository and reads the branch back (opt-in, ADR-0002).

## Commits of failed jobs

A job can push and then fail, for example because its answer was refused. Its result then holds `branch` and `headCommit` too, so that nobody pushes the same work again ([Merge accepted changes](../../workflows/generated-jobs/README.md#merge-accepted-changes)).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-030`](../../../../docs/specs/L2.md#l2-030-run-the-agent) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | The node starts the agent with the resolved profile, using the job prompt plus a standard preamble. The preamble tells the agent its job ID, its workspace, and that it must end with a summary. Output (stdout and stderr) is recorded and also streamed to subscribers. The job succeeds when the agent exits with code 0 before its timeout (default 1800 s, configurable 60-14,400 s per profile). A non-zero exit, a timeout or a failure to start makes the job fail. The result summary is the last 4000 characters of the output. When `pushBranch` is true and the workspace has new commits, the node pushes them to the branch `tutti/<jobId>`, and records the branch name and head commit in the result. |

## Diagrams

### System context

The push goes to the job's own remote with the user's credentials.

![System context — Push the job branch](diagrams/c4-context.png)

### Containers

The worker pushes from the workspace and records the result in the ledger.

![Containers — Push the job branch](diagrams/c4-container.png)

### Components

Push logic lives with the checkout logic, behind the process seam.

![Components — Push the job branch](diagrams/c4-component.png)

### Class structure

The push result carries the branch, the head commit or the error.

![Class structure — Push the job branch](diagrams/class.png)

### Push after a successful run

Nothing is pushed unless HEAD moved; a failed push fails the job.

![Push after a successful run — Push the job branch](diagrams/sequence-push.png)
