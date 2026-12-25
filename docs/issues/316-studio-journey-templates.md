# 316 — Share workflows for the 21 photographer journeys

**Status:** Open · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

A photographer can run each of the 21 studio journeys, from setting up through photo retention, from workflows shared in this repository.

## Requirements

- To be added (L2-NNN)
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-098](../specs/L2.md#l2-098-upload-and-download-workflows) — Upload and download workflows
- [L2-257](../specs/L2.md#l2-257-workflow-pauses) — Workflow pauses

## Design

- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md) — to be updated

## Acceptance criteria

1. Shared workflow files cover all 21 journeys listed below. Related journeys can share a file, and a table in `docs/workflows/README.md` maps each journey to its file.
2. A combined workflow takes a finished shoot from upload through review, AI suggestions, client gallery and public gallery.
3. Choosing photos, inviting clients, changing prices, publishing and permanently deleting each wait for the owner's approval in that run. Nothing can approve them automatically.
4. Running a workflow again does not repeat uploads, invitations or publications that already succeeded.
5. The files hold no addresses, credentials, client details or local paths. These are parameters, sign-ins and folder names.
6. Automated tests run every file against a fake studio with fake agents, including a declined approval and a failed step.
7. Each journey is then run once against a non-production studio with test data. Record the run and the result per journey, and open issues for any that fail.

## Journeys

1. Sign in and recover account access
2. Configure studio contact details
3. Configure studios and travel base
4. Manage photographers and schedules
5. Manage studio equipment inventory
6. Manage preferred vendors
7. Configure quotation rates
8. Configure quotation discount rules
9. Configure print options and prices
10. Manage marketing website content
11. Publish package promotions
12. Write and publish blog articles
13. Review contact inquiries
14. Manage photography sessions
15. Upload session photos
16. Review session photos manually
17. Get Azure AI photo suggestions
18. Invite clients and assign session galleries
19. Review client print requests
20. Curate and publish public galleries
21. Manage session photo retention

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — N/A, workflow files only
- [ ] 4. HTML mocks match the design (UI) — N/A, workflow files only
- [ ] 5. Design system updated (UI) — N/A, workflow files only
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).
- Depends on [310](310-start-workflow-from-client.md), [311](311-decide-at-a-pause.md), [312](312-pass-files-between-steps.md), [313](313-local-folders-for-jobs.md), [314](314-named-sign-ins-for-jobs.md), [315](315-tool-servers-for-jobs.md).

What the code does today, read at `034f8a29` (0.1.235):

- `docs/workflows/` has four shared workflows, none for a business app.
- The studio app's own record lists photo upload as 80% complete and Azure AI photo suggestions as 90%. Finishing them is work for the studio's repository, and those two journeys cannot pass AC7 before that.
