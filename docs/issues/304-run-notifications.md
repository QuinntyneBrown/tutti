# 304 — Tell the owner when a run finishes or needs help

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

The owner hears about a problem when it happens, not the next morning, and gets a clear summary when the work is done.

## Requirements

- [L2-281](../specs/L2.md#l2-281-emails-about-a-run) — Emails about a run
- [L2-258](../specs/L2.md#l2-258-branded-email) — Branded email
- [L2-257](../specs/L2.md#l2-257-workflow-pauses) — Workflow pauses

## Design

- [Branded email](../detailed-designs/workflows/send-branded-email/README.md)
- [Pause a workflow](../detailed-designs/workflows/pause-workflow/README.md)

## Acceptance criteria

1. Per workflow, choose email for: finished, failed, needs review, and no progress for a chosen time. Use the existing email account.
2. Send one message per event. Group events within five minutes. A restart never sends duplicates.
3. The finished message gives counts of succeeded, failed and skipped jobs, elapsed time and a link. Keep prompts and job output out of it.
4. The needs-help message names the step, the cause and the action that would unblock it.
5. Delivery failure is visible, can be retried and never holds up the run.
6. Existing pause emails are unchanged.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI) — N/A — uses the existing email pattern, checkbox, number field and inline message
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [291 — Run long workflows unattended](291-epic-unattended-workflows.md).
- Depends on [292](292-unattended-run-score.md).

What the code does today, read at `484e950` (0.1.215):

- Email exists only for pause cards. `WorkflowNotifications` reads its queue from `workflow_pauses`, so a failed run, a review hold and a finished run send nothing.

## Result

Shipped as [L2-281](../specs/L2.md#l2-281-emails-about-a-run).

- Magic Patterns: [Unattended runs · 291](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=pdbjPRvVXwXFV5JLTj5nuF), state options.
- Tests use a fake mailer. No real email was sent.
