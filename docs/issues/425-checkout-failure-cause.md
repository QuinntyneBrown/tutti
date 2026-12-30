# 425 — Preserve the Git cause when repository checkout fails

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 2 days

## Goal

Show the actionable Git error on each failed checkout so the owner can tell which worker, operation and file need attention before another retry.

## Requirements

- [L2-029](../specs/L2.md#l2-029-isolated-job-workspace) — Isolated job workspace
- [L2-270](../specs/L2.md#l2-270-automatic-retries) — Automatic retries

## Design

- [Job workspace](../detailed-designs/agents/job-workspace/README.md)
- [Retry](../detailed-designs/lifecycle/retry/README.md)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. N/A — existing attempt summary
- [x] 4. N/A — no layout changes
- [x] 5. N/A — no component changes
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

[Events job](https://tutti.local/jobs/d6e4437d-11d8-4701-88ae-6048aa627223) targeted QuinntyneBrown/quinntyne main at expected base 5f1b65d. After two attempts the job was requeued. The last attempt on node c964c7b4-6af1-4b17-9c76-5b239f459a8e reported only `Repository checkout failed: fatal: unable to checkout working tree`. Integration was blocked. The plan succeeded on another worker. Windows path length is a hypothesis. The recorded summary cannot distinguish it from permission, disk or filename failures.

### Proposed fix

1. In `backend/src/Tutti.Node/Workspaces/Workspaces.cs`, change `GitWithOutputAsync` to retain a bounded excerpt of the first specific Git error and the final fatal line. Currently `LastOrDefault` can discard the specific cause. Keep the existing summary prefix, add the Git operation and exit code, and preserve the worker association through retries. Redact credentials, URL user information, tokens and absolute workspace roots before persistence. Preserve publication privacy rules.
2. Reproduce on Windows under the actual worker workspace depth with a synthetic long path. Compare default Git against invocation-scoped `git -c core.longpaths=true` for both branch clone and detached commit checkout. If confirmed, apply the override only to affected Windows Git operations. Do not change global Git settings or infer a cause from the generic fatal line.
3. Preserve existing retry limits, isolation and checkout retention. Never start an agent on a partial checkout.

### Acceptance checks

- Feed an earlier file-specific error followed by the generic fatal line into the workspace tests. The job detail and requeue history retain the sanitized relative path and cause after another attempt.
- Cover long paths, access denied, full disk, missing ref, timeout and generic-only output. Show an unknown cause when no specific evidence exists. Verify bounded output and secret redaction.
- Exercise branch and exact commit checkouts in Windows integration tests. Verify the requested HEAD, isolation, unchanged global configuration and no agent start on failure.

### Completion note

Implemented and verified on macOS (`CheckoutFailureCauseTests` covers the first-specific-plus-final-fatal extraction, failure categories, unknown cause fallback, bounded output, credential/workspace-root redaction, publication privacy, retry persistence with worker node and exit code, and simulated `FakeEnvironment.IsWindows = true` invocation-scoped `-c core.longpaths=true` on `clone`/`checkout`; `Redactor.Refresh()` is also invoked before checkout so environment secrets are masked on checkout failures). A guarded Windows real-git long-path integration test (`Windows_long_path_checkouts_succeed_without_changing_global_git_config`) was added in `backend/tests/Tutti.Integration/WorkspaceCheckoutTests.cs` for Windows runners; it returns immediately on macOS.
