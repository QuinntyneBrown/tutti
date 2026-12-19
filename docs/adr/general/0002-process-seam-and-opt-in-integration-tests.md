# ADR-0002: A process seam, and real git only in opt-in integration tests

**Date:** 2026-12-19
**Category:** general
**Status:** Accepted
**Deciders:** Claude (on the user's standing authority to unblock decisions)

## Context

Slices 014, 015, 016 and 018 start child processes: the agent CLI's `--version` probe, `git clone`, the agent itself and `git push`. [L2-057](../../specs/L2.md#l2-057-test-seams) AC1 says the full test suite starts no child process, and `RealWorldGuard` blocks real adapters in every test process. Issues 015 and 018 ask for tests against a local bare repository, which needs the real `git`.

## Decision

- Every child process the node starts goes through one seam, **`IProcessRunner`** (`RunAsync(ProcessSpec, onOutput, ct)` returning exit code and timeout flag). The real `ProcessRunner` calls `RealWorldGuard.Check`, passes arguments as an argument list (never a shell), and kills the whole process tree on timeout or cancellation.
- `IAgentRunner` stays as the agent-specific seam; its real implementation uses `IProcessRunner`.
- Acceptance tests use **`FakeProcessRunner`** from `Tutti.Testing`, whose script answers by executable and arguments (for example `git clone … --branch main` creates the workspace files; an unknown ref exits `128` with git's message).
- Tests that need the real `git` (a local bare repository) live in `backend/tests/Tutti.Integration`, run only when `TUTTI_INTEGRATION=1`, and lift the guard for their own process. `npm test` does not run them, so L2-057 AC1 holds; `node scripts/test.mjs integration` runs them on demand.

## Options Considered

### Option 1: process seam + opt-in integration tests (chosen)
- **Pros:** L2-057 AC1 stays true; acceptance tests are fast and deterministic; real git behaviour is still checked on demand.
- **Cons:** the fake's git model is simpler than git; integration tests are not run on every push.

### Option 2: allow `git` in the default suite
- **Pros:** tests exercise real clones every time.
- **Cons:** breaks L2-057 AC1 and needs `git` on every developer machine; slower.

## Consequences

### Positive
- Process handling (argument lists, timeouts, process-tree kill) lives in one class.

### Negative
- Two test projects to keep in step for git behaviour.

## References

- [Issue 014](../../issues/014-agent-profiles-and-probe.md), [015](../../issues/015-isolated-job-workspace.md), [016](../../issues/016-local-worker-runs-agent.md), [018](../../issues/018-push-job-branch.md)
