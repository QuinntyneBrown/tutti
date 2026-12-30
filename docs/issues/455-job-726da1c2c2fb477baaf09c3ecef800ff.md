# 455 — Investigate failed job 726da1c2-c2fb-477b-aaf0-9c3ecef800ff

**Status:** Completed · **Type:** Slice · **Journey:** J14 · **Effort:** 0 days

## Goal

Investigate the report below and document the resolution.

## Requirements

[L2-345 AC6](../specs/L2.md#l2-345-automatic-git-publication-of-filed-issues) under L1-017, shared with #436–478.

## Design

[Issue isolation](../detailed-designs/observability/file-issues/README.md#test-isolation-l2-345-ac6)

## Definition of done

- [x] 1. Update requirements
- [x] 2. Update J14 (shared effort counted once in #436)
- [x] 3–5. N/A — backend and test configuration only, no UI changes
- [x] 6. Document configuration precedence
- [x] 7. Reproduce the leak, test isolation and run npm test
- [x] 8. Close and publish with the shared fix

## Resolution

The unsupported model matches the simulated failure in [AutomaticRetryTests](../../backend/tests/Tutti.Acceptance/AutomaticRetryTests.cs). Test nodes inherited the installed service’s issue path. The regression in IssueAutoPublishTests reproduced a write to a disposable checkout. Each test node now keeps its own reports and publication requires explicit test configuration. Agent processes drop the host issue settings. WorkflowFailureResilienceTests covers blocked dependents, preserved checkpoints and a single resume.

## Notes

    Job: 726da1c2-c2fb-477b-aaf0-9c3ecef800ff
    Run: ca44a6a8-0427-4597-999f-728288f0e17c
    Step: Job 1
    Worker: 2e6fcf80-dd4b-460b-8093-0e53828e0118
    Tutti version: 0.1.358
    Completed: 2026-12-30T12:10:06.8898460+00:00
    Attempts: 1
    Cause: agent-error
    Exit code: 1
    Owner: Unassigned
    Occurrences: 3
    
    ## Impact
    Step "Job 1" in workflow ca44a6a8-0427-4597-999f-728288f0e17c; downstream dependent steps stay Blocked until resolved.
    
    ## Reproduction
    Re-run step "Job 1" with sanitized inputs and observe cause `agent-error`.
    
    ## Regression test requirement
    Add an automated test reproducing `agent-error` on "Job 1" verifying downstream steps stay Blocked, checkpoints persist, and resume runs exactly once.
    
    ## Sanitized diagnostics
    The 'gpt-6-luna' model is not supported when using Codex with a ChatGPT account.
    
    ## Occurrences
    - 2026-12-30T12:10:06.8898460+00:00 · job `726da1c2-c2fb-477b-aaf0-9c3ecef800ff` (attempt 1) · run `ca44a6a8-0427-4597-999f-728288f0e17c` · worker `2e6fcf80-dd4b-460b-8093-0e53828e0118`
- 2026-12-30T12:10:46.8898460+00:00 · job `726da1c2-c2fb-477b-aaf0-9c3ecef800ff` (attempt 2) · run `ca44a6a8-0427-4597-999f-728288f0e17c` · worker `2e6fcf80-dd4b-460b-8093-0e53828e0118`
- 2026-12-30T12:13:01.8890000+00:00 · job `726da1c2-c2fb-477b-aaf0-9c3ecef800ff` (attempt 3) · run `ca44a6a8-0427-4597-999f-728288f0e17c` · worker `2e6fcf80-dd4b-460b-8093-0e53828e0118`
