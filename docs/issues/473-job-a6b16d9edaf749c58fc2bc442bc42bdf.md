# 473 — Investigate failed job a6b16d9e-daf7-49c5-8fc2-bc442bc42bdf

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

The missing output after publication matches the simulated failure in [JobWorkerTests](../../backend/tests/Tutti.Acceptance/JobWorkerTests.cs). Test nodes inherited the installed service’s issue path. The regression in IssueAutoPublishTests reproduced a write to a disposable checkout. Each test node now keeps its own reports and publication requires explicit test configuration. Agent processes drop the host issue settings. WorkflowFailureResilienceTests covers blocked dependents, preserved checkpoints and a single resume.

## Notes

    Job: a6b16d9e-daf7-49c5-8fc2-bc442bc42bdf
    Run: standalone
    Step: Fix the bug
    Worker: 73d07134-d419-4f7f-8813-d5efe8159637
    Tutti version: 0.1.358
    Completed: 2026-12-30T12:10:12.0610000+00:00
    Attempts: 1
    Cause: output-rejected
    Exit code: 0
    Owner: Unassigned
    Occurrences: 1
    
    ## Impact
    Standalone job "Fix the bug" (a6b16d9e-daf7-49c5-8fc2-bc442bc42bdf).
    
    ## Reproduction
    Repository: https://github.com/example/project.git@main
    Re-run step "Fix the bug" with sanitized inputs and observe cause `output-rejected`.
    
    ## Regression test requirement
    Add an automated test reproducing `output-rejected` on "Fix the bug" verifying downstream steps stay Blocked, checkpoints persist, and resume runs exactly once.
    
    ## Sanitized diagnostics
    The agent wrote no output
    
    ## Occurrences
    - 2026-12-30T12:10:12.0610000+00:00 · job `a6b16d9e-daf7-49c5-8fc2-bc442bc42bdf` (attempt 1) · worker `73d07134-d419-4f7f-8813-d5efe8159637`
