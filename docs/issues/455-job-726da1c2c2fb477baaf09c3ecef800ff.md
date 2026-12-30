# 455 — Investigate failed job 726da1c2-c2fb-477b-aaf0-9c3ecef800ff

**Status:** Open · **Type:** Slice · **Journey:** J14 · **Effort:** TBD

## Goal

Investigate the report below and document the resolution.

## Requirements

To be determined during triage.

## Design

To be determined during triage.

## Definition of done

- [ ] 1. Update requirements
- [ ] 2. Update journeys
- [ ] 3. Confirm UI designs if applicable
- [ ] 4. Update HTML mocks if applicable
- [ ] 5. Update the design system if applicable
- [ ] 6. Write detailed design
- [ ] 7. Add failing acceptance coverage, implement and run npm test
- [ ] 8. Update status and push to main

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
