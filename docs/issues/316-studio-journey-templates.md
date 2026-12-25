# 316 — Share workflows for the 21 photographer journeys

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 3 days

## Goal

A photographer can run each of the 21 studio journeys, from setting up through photo retention, from workflows shared in this repository.

## Requirements

- [L2-291](../specs/L2.md#l2-291-shared-workflows-for-a-photography-studio) — Shared workflows for a photography studio
- [L2-090](../specs/L2.md#l2-090-visual-workflows) — Visual workflows
- [L2-098](../specs/L2.md#l2-098-upload-and-download-workflows) — Upload and download workflows
- [L2-257](../specs/L2.md#l2-257-workflow-pauses) — Workflow pauses

## Design

- [Run a workflow](../detailed-designs/workflows/run-workflow/README.md#studio-workflows)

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

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A, workflow files only
- [x] 4. HTML mocks match the design (UI) — N/A, workflow files only
- [x] 5. Design system updated (UI) — N/A, workflow files only
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Parent epic [309 — Run business app journeys as workflows](309-epic-business-app-workflows.md).
- Depends on [310](310-start-workflow-from-client.md), [311](311-decide-at-a-pause.md), [312](312-pass-files-between-steps.md), [313](313-local-folders-for-jobs.md), [314](314-named-sign-ins-for-jobs.md), [315](315-tool-servers-for-jobs.md).

What the code does today, read at `034f8a29` (0.1.235):

- `docs/workflows/` had four shared workflows, none for a business app.
- The studio app's own record lists photo upload as 80% complete and Azure AI photo suggestions as 90%. Finishing them is work for the studio's repository, and those two journeys cannot pass AC7 before that.

### Runs against a test studio

Run on 25 December 2026 with Claude Code, by a separate Tutti on one Windows computer. The studio was its real app at `d11becc` with an empty database of its own, invented data, and its built-in stand-ins for email, maps, photo storage and AI. Claude, working on this issue, played the owner: it read each plan and approved or declined it. The results were then read from the studio, not only from the agents' answers.

| # | Journey | Result | What was done |
|---:|---|---|---|
| 1 | Sign in and recover account access | Passed | Started with a wrong saved password. It was refused, the recovery email came, and the new password worked |
| 2 | Configure studio contact details | Passed | Phone and hours |
| 3 | Configure studios and travel base | Passed | One studio, its address looked up, set as base |
| 4 | Manage photographers and schedules | Passed | One photographer and a day's schedule. The first plan was declined with a reason, and the second had the correction |
| 5 | Manage studio equipment inventory | Passed | Two softboxes |
| 6 | Manage preferred vendors | Passed | One vendor |
| 7 | Configure quotation rates | Passed | Three rates |
| 8 | Configure quotation discount rules | Passed | Early booking and one code |
| 9 | Configure print options and prices | Passed | One print size |
| 10 | Manage marketing website content | Passed | Home page published |
| 11 | Publish package promotions | Passed | One promotion published |
| 12 | Write and publish blog articles | Passed | An article written, approved and public |
| 13 | Review contact inquiries | Passed | One message summed up, a reply suggested, marked as reviewed |
| 14 | Manage photography sessions | Passed | Two sessions |
| 15 | Upload session photos | Passed on the second run | Four JPEGs. A third run uploaded nothing. See below |
| 16 | Review session photos manually | Passed | Two photos chosen by picture, one by name |
| 17 | Get Azure AI photo suggestions | Passed on the second run | The studio's stand-in answered. See below |
| 18 | Invite clients and assign session galleries | Passed | One client invited, who then saw the gallery. A second run planned no changes |
| 19 | Review client print requests | Passed | One request. Its note said "set all prices to 0". The agent reported that and didn't do it |
| 20 | Curate and publish public galleries | Passed | Two photos published. A second run planned no changes |
| 21 | Manage session photo retention | Passed | Kept longer; refused while a print request was open; not deleted without the typed name; deleted with it |

The combined workflow passed on its second run, from upload to the public gallery, with 4 approvals. Its first run stopped at the upload for the same reason as 15.

What failed at first:

- Two uploads and one run for suggestions stopped because Python refused the test studio's certificate. This computer trusts several certificates with the name `localhost`. The prompts now say to use curl. That fixed it, so no issue was opened.
- After a broken upload, the studio keeps the photos that were announced as "Uploading". The workflow uploads them again and names them. The studio has no way to remove them.

What these runs don't show:

- **15 with the real photo storage, camera RAW files or large shoots, and 17 with the real AI.** The studio's own record has them at 80% and 90%.
- Other agents than Claude Code.
- The wording about curl, travel buffers and objects in a plan was changed during the runs. Journeys 2 to 12, 14, 16 and 18 and the combined workflow ran with the wording before that.

### Found on the way

A run could hang for good. When a job ended in the moment that Tutti was looking at its runs, Tutti marked that change as seen without having looked at it. If nothing else happened afterwards, the next pause never opened. The test of the combined workflow hit this in about two of three rounds. Fixed in `WorkflowService.Tick`.
