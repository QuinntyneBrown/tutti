# Isolated job workspace

## Overview

An agent edits files, so each job needs a folder of its own that no other job touches, and, when the job names a repository, a fresh checkout of the requested ref made with the user's own git credentials. Old workspaces must not fill the disk. This feature creates, checks out and cleans up job workspaces.

- **workspace** — `<data>/workspaces/<jobId>` (the job ID in 32-digit form), owned and readable only by the user on Unix
- **checkout** — a shallow clone of the repository at the job's ref through the user's `git`, with terminal prompts turned off
- **janitor** — the background sweep that deletes finished jobs' workspaces

## Description

For [L2-029 AC5](../../../specs/L2.md#l2-029-isolated-job-workspace), a failed checkout with a disabled credential prompt uses the [publication sign-in guidance](../agent-profiles/README.md#git-publication) in place of the raw Git diagnostic. The checkout failure prefix and operation identify the failed step.

- **`WorkspaceProvider`** (`backend/src/Tutti.Node/Workspaces/Workspaces.cs`) — the real `IWorkspaceProvider`. `PathFor(jobId)` resolves the full path and throws if it does not start with the workspaces root (L2-029 AC3). `CreateAsync` moves the previous folder to a unique sibling named `<jobId>.attempt-<randomId>` before creating an empty one (AC6). A folder that cannot be moved stays where it is, and the attempt gets [another folder](#leftover-processes-and-locked-folders). The new workspace is private (mode `0700` on Unix); `DeleteAsync` deletes [whatever the job left](#deleting-a-folder); `ListAsync` lists each job ID once, including jobs with only a saved attempt. Cleanup removes the active path and saved attempts for that ID together.
- **`JobWorkspaces.PrepareAsync(job)`** — creates the workspace and, for a job with a repository, runs git through `IProcessRunner` with `GIT_TERMINAL_PROMPT=0` and `GCM_INTERACTIVE=never`. For [authorized Windows publication](../agent-profiles/README.md#git-publication), omit the latter override and suppress raw checkout errors. A branch or tag ref uses `git clone --depth 1 --no-tags --branch <ref> -- <url> <path>`; no ref clones the default branch; a 40-hex commit SHA uses `init`, `remote add`, `fetch --depth 1 origin <sha>` and `checkout --detach FETCH_HEAD`. On Windows (`IProcessEnvironment.IsWindows`), `clone` and `checkout` prepend invocation-scoped `-c core.longpaths=true` without modifying global Git configuration. Each git step has a 10-minute timeout. A failure returns `Repository checkout failed: <summary>` and `PreparedWorkspace.ExitCode`, and the worker (slice 016) fails or requeues the job without starting the agent.
- **`WorkspaceJanitor`** — a background service that sweeps every 15 minutes on the injected clock. It deletes the workspace of a job that is terminal (or unknown) once 24 h have passed since it completed, and every finished job's workspace at once when free space on the data disk (`IDiskSpace`) is below 1 GiB. Workspaces of active jobs are never deleted.
- **Tests** — acceptance tests drive git through `FakeProcessRunner` and disk space through `FakeDiskSpace`; `backend/tests/Tutti.Integration/WorkspaceCheckoutTests` clones a branch and a commit from a real local bare repository and checks a missing ref (opt-in, ADR-0002).

### Checkout failure diagnostics and Windows long paths (425)

Non-publication Git failures are formatted by three focused helpers in `Workspaces.cs` so the specific cause survives generic trailing `fatal:` lines (such as `fatal: unable to checkout working tree`) without leaking secrets or host paths:

- **`GitOperation(args)`** — skips leading `-c <key=value>` and `-C <dir>` pairs and returns the actual Git subcommand (`clone`, `checkout`, `fetch`, `push`), ensuring `-c` is never reported as the failed operation.
- **`SanitizeGitText(text, workspacePath)`** — redacts URL user information (`scheme://user:pass@` → `scheme://[REDACTED]@`), HTTP `Basic` credentials, known tokens and environment secrets (`Redactor`, falling back to `Redactor.RedactKnownTokens` when constructed without DI), and absolute workspace roots (turning paths inside the workspace into relative paths and replacing the workspaces root with `<workspaces>/`). Newlines and tabs collapse to single spaces.
- **`FormatGitFailure(operation, exitCode, lines, workspacePath)`** — extracts the first specific diagnostic (`error:`, non-generic `fatal:`, non-progress `remote:`, or non-noise output line) and the final `fatal:` line. Generic-only lines (`fatal: unable to checkout working tree`, `fatal: checkout failed`) or empty/progress-only output report `cause unknown` without inferring an unverified root cause. Each part is bounded (`240` chars, or `512` chars when single) and the complete message is capped at `600` chars with the format `git <operation> failed (exit <code>): <detail>`.
- **`PreparedWorkspace.ExitCode`** — propagates the non-zero Git exit code to `JobWorker`, which records it on both `JobRequeued.Attempt` (`FailedAttempt`) and `JobCompleted`.
- **Publication privacy** — when `ForPublication` is active, raw Git output remains suppressed; failures return `git <operation> failed (exit <code>).` or the credential sign-in guidance (L2-029 AC4, AC5).
- **Windows long paths** — when `IProcessEnvironment.IsWindows` is true, `PrepareAsync` prepends `-c core.longpaths=true` to the `clone` and `checkout` invocations. After either succeeds, run `git config --local core.longpaths true` in the new workspace before recording HEAD (482). This lets the agent use plain Git commands on the same paths. Treat configuration failure as a preparation failure with the same publication privacy rules. Global Git configuration is never changed, workspace isolation is preserved, and an agent never starts on a partial checkout.

### Go on from the last attempt

`KeptCheckouts.cs` decides whether an attempt goes on in the old checkout ([L2-274](../../../specs/L2.md#l2-274-go-on-from-the-last-attempt)).

- `CheckoutRecord` is a JSON file beside the checkout. It holds the remote, ref, start commit, branch, agent, session, session totals and the agent's process. It is written as things happen, so it is right after a crash.
- It isn't in the ledger, because it means nothing on another computer. It isn't in the checkout, because the agent could change it there.
- `JobState.PreviousRun` names the computer and reason of the last return to the queue. Only that computer goes on. A checkout from before another computer's run is out of date.
- `git fsck --connectivity-only` finds objects that a power cut lost. It adds a few seconds in a large repository.
- `AgentArguments.Resume` adds `--resume <id>` for Claude Code, and `resume -- <id>` for Codex. An owner's own arguments are never rewritten.
- A resumed session counts its earlier use again. `AgentEvents` subtracts the saved totals, so each attempt reports only what it added.
- A lost session is recognised by the CLI's own message, checked against Claude Code 2.1.358 and Codex 0.180.0. Another message costs one attempt.
- On another computer, commits that weren't pushed are missing. An ordinary job pushes only at its end, so it starts over there.

![The next attempt goes on](diagrams/sequence-continue.png)

### Leftover processes and locked folders

An agent can exit and leave a development server or build server behind. Its parent is gone, so walking the process tree no longer finds it. On Windows it also locks the folder ([L2-353](../../../specs/L2.md#l2-353-stop-leftovers-and-leave-locked-folders-behind)).

- `ProcessSpec.Scope` holds the job ID for the agent, its evaluator and the step checks. Git and tool servers have none, so a credential helper that Git starts lives on.
- `ProcessScope` finds everything that a scoped process started. `ProcessRunner` ends the scope when the process exits, before it waits for the rest of the output.
- On Windows the scope is a job object that ends its processes when closed, so a crash of the node ends them too. A process is added just after it starts. A child that it started before that moment would be missed.
- On Linux and macOS each process inherits a variable named after the job ID. The scope finds it in `/proc/<pid>/environ` or through `ps -E`, sends SIGTERM, then SIGKILL after 5 s. macOS hides the environment of its own protected programs, such as `/bin/sleep`, so one of those can be missed.
- `StopLeftoversAsync(jobId)` runs before the next attempt's workspace is prepared and before a stranded cancel is confirmed. It covers a crash on Linux and macOS.
- Agents run with `MSBUILDDISABLENODEREUSE=1`. Otherwise a build in one job could borrow a build server from another job and lose it when that job ends.
- `WorkspaceProvider.IsFreeAsync` moves the folder aside and back. Windows refuses that while any program has a file or folder inside open. It tries for 3 s, because Windows releases files a moment after a process ends. If the node stops between the two moves, the checkout is simply set aside.
- `CreateAsync` leaves a locked folder alone and creates `<jobId>.copy-<n>`. `Find` returns the highest `n`. Once every older folder has been set aside, `<jobId>` is used again.
- A fresh copy is a new checkout. Work that was only in the locked folder stays there until clean-up.

![A locked folder is left behind](diagrams/sequence-locked.png)

### Deleting a folder

`WorkspaceProvider.ForceDelete` deletes workspaces, saved attempts, input folders and publication scratch folders ([L2-354](../../../specs/L2.md#l2-354-delete-whatever-a-job-left-in-its-folder)).

- On Windows it uses the `\\?\` form of the path. Without it, Windows reads `report.` as `report` and `nul` as a device, so the folder could never be deleted. Git Bash and Node.js can create such names.
- It walks the folders itself and never enters a link. A link that leads back to a parent would have no end, and one that leads outside would change the user's own files.
- On Windows it clears the read-only attribute of files and folders, and removes links to folders itself, because .NET's recursive delete fails on a junction. On Linux and macOS it makes every folder writable first.
- A file in use doesn't stop the rest. The error comes at the end, and `WorkspaceJanitor` tries again at its next sweep.

### Review-only verification (L2-338)

Agents always run with full unrestricted permissions (`AGENTS.md`). For a step marked **Review only** (`JobDraft.ReviewOnly` / `WorkflowCard.ReviewOnly`), Tutti enforces read-only outcomes by inspecting the checkout and remote branch after the agent ends instead of restricting tools:

- `ReviewOnly` requires a repository and cannot be combined with `PushBranch` or merging (`WorkflowPolicy.Integrate`).
- `IssueReview.Advance` always sets `ReviewOnly = true` on generated `"review"` jobs.
- `KeptCheckouts.ContinueAsync` immediately returns `null` when `job.Draft.ReviewOnly` is true so retries always start from a clean checkout.
- `JobWorker.RunAsync` collects artifacts and reads the output **before** checking cleanliness, so the review's report and published files are preserved even when it fails.
- `JobWorkspaces.CheckReviewCleanAsync` runs:
  1. `git status --porcelain --untracked-files=normal` (Git ignores `.gitignore`d build outputs).
  2. `git rev-list <baseCommit>..HEAD` for new local commits.
  3. `git ls-remote --heads origin <branch>` without fetching; if the remote tip differs from `baseCommit`, checks `git cat-file -e <remoteSha>^{commit}` locally. Exit 0 proves the commit originated in this checkout (avoiding false positives from unrelated pushes by others); Tutti reports the commit without undoing it.
- Violations record `JobCompleted` with `Outcome = Failed`, `Cause = FailureCauses.ReviewModified` (`"review-modified"`), and `ReviewViolation(ChangedFiles, NewCommits, PushedCommit)`. Dependent steps do not start.

![Review-only post-run verification](diagrams/sequence-review-only.png)

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-029`](../../../../docs/specs/L2.md#l2-029-isolated-job-workspace) | [`L1-008`](../../../../docs/specs/L1.md#l1-008-agent-execution-on-a-node) | Each job runs in a new folder under `<data>/workspaces/<jobId>`. If the job names a repository, the node clones it at the requested ref with the user's own git credentials. The workspace is deleted 24 h after the job finishes, or at once when disk space falls below 1 GiB. |
| [L2-274](../../../specs/L2.md#l2-274-go-on-from-the-last-attempt) | [L1-032](../../../specs/L1.md#l1-032-unattended-workflows) | An attempt goes on in the last one's checkout and session. |
| [L2-353](../../../specs/L2.md#l2-353-stop-leftovers-and-leave-locked-folders-behind) | [L1-008](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | Stop what an attempt left running, and start in a fresh copy when the folder is locked. |
| [L2-354](../../../specs/L2.md#l2-354-delete-whatever-a-job-left-in-its-folder) | [L1-008](../../../specs/L1.md#l1-008-agent-execution-on-a-node) | Delete a job's folder whatever names, attributes or links it holds. |
| [L2-338](../../../specs/L2.md#l2-338-fail-a-review-job-that-changed-the-code) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Fail a review-only job with `review-modified` if its checkout has tracked/untracked edits, new commits, or pushed a commit to the target branch, keeping its report and artifacts. |

## Diagrams

### System context

The node clones with the user's git and their existing credentials.

![System context — Isolated job workspace](diagrams/c4-context.png)

### Containers

Workspaces sit beside the database in the node's data folder.

![Containers — Isolated job workspace](diagrams/c4-container.png)

### Components

Checkout and clean-up both work through the provider seam.

![Components — Isolated job workspace](diagrams/c4-component.png)

### Class structure

`PreparedWorkspace` carries either the path or the checkout error.

![Class structure — Isolated job workspace](diagrams/class.png)

### Prepare a workspace with a repository

A failed clone stops the job before the agent starts (L2-029 AC2).

![Prepare a workspace with a repository — Isolated job workspace](diagrams/sequence-checkout.png)

### Clean up workspaces

Only finished jobs lose their workspace: after 24 h, or at once on low disk.

![Clean up workspaces — Isolated job workspace](diagrams/sequence-cleanup.png)

## Claim to launch (411)

Measure provider resolution, checkout or continuation, publication checks, input assembly and launch preparation with monotonic timestamps. Include job identity and phase, never input content. A small remote workflow input can use the same immutable library version when its producer is present. Require matching source job, file identity, size and content hash. Respect deletion and local scope. Copy bytes into the attempt’s fresh read-only folder. On cache miss use normal retry and verification. Keep explicit remote downloads on their existing path.
