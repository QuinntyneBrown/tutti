# 099 — The Jobs page and the job's page show each job's client

**Status:** Completed · **Type:** Slice · **Journey:** J19 · **Effort:** 3 days

Epic: [094 — Client tokens](094-epic-client-tokens.md)

## Goal

On the Jobs page and on the job's own page, the owner sees which client sent each job, and whether it is a command-line tool or a web app, on every computer in the factory, and can list only one client's jobs.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-063](../specs/L2.md#l2-063-show-which-client-sent-each-job) — Show which client sent each job (AC1-AC7)
- [L2-036](../specs/L2.md#l2-036-factory-page-and-jobs-list) — Factory page and jobs list: the row shows the client, and the list gains the **Sent by** filter
- [L2-038](../specs/L2.md#l2-038-job-detail-drawer) — Job detail drawer: it becomes the job's own page, at `/jobs/<id>`, with a **Jobs** link back, as the Job Detail design shows; its facts gain **Sent by**
- [L2-061](../specs/L2.md#l2-061-rename-and-revoke-client-tokens) — Rename and revoke client tokens (AC4, moved here from [097](097-rename-and-revoke-client-tokens.md): it needs jobs that carry their client)

## Design

- Detailed design, written at step 6: updates to `docs/detailed-designs/web-ui/job-board/README.md` and `docs/detailed-designs/web-ui/job-detail/README.md`
- Magic Patterns: the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) screen (clients `none`, `one`, `many`; the row's sender and the **Sent by** filter) and the [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) screen (states `default`, `loading`, `error`; jobs `running` and `from-app`).
- Design gap, closed at step 3: the [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V) screen shows the facts, the Callback and the Output schema, but not the live output, the result and the dependencies that L2-038 asks for. Add them to it from the drawer in the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) screen (overlays `job-detail-*`), as screens of the [Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=jZ2Uged67cfRi82E3uhKt7) design, before the mocks.

## Depends on

- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)
- [023 — Job board](023-job-board.md)
- [026 — Job detail drawer](026-job-detail-drawer.md)

## Scope

- The job's page at `/jobs/<id>`, opened from a row, with a **Jobs** link back to the list as it was (filters kept): the title, kind, status, priority and actions, the status track, and the facts (**Sent by**, **Computer**, **Running for** or **Took**, **Attempt**, **Repository**, **Needs**), with loading and error ("Couldn't load this job") states. The drawer's other parts move to it, and the drawer goes.
- The job row: the sender icon and the client name before the repository, cut with an ellipsis on narrow screens.
- The **Sent by** filter on the Jobs page, shown when a listed job came from a client, and its no-results text.
- `kind` read from the job's `client`.

## Out of scope

- Searching the Jobs page by client name.
- The Callback and Output schema sections: [111](111-signed-callbacks.md) and [103](103-json-output-schema.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-063 AC1**: Given a job sent by the command-line client "Invoice bot", when the Jobs page shows it, on this computer or on a peer, then its row shows a terminal icon and "Invoice bot" before the repository.
- **L2-063 AC2**: Given that job's page is open, then **Sent by** reads "Invoice bot · command line"; given a job sent by "Phone app", whose token has a web origin, then it reads "Phone app · web app"; given a job queued in the UI of "Kofi's ThinkPad", then it reads "Tutti app on Kofi's ThinkPad".
- **L2-063 AC3**: Given the token was renamed to "Billing bot" after the job was sent, when the page is reloaded, then the job still shows "Invoice bot".
- **L2-063 AC4**: Given the **Sent by** filter is set to "Invoice bot", then only its jobs are listed; set to "Tutti app", only jobs queued in the UI; and given no listed job matches, then the list reads "Nothing from Invoice bot right now." with **Clear filters**.
- **L2-063 AC5**: Given no listed job came from a client, when the Jobs page is shown, then it has no **Sent by** filter.
- **L2-063 AC6**: Given a viewport under 576 px, when a client's job is shown in either theme, then the client name is cut with an ellipsis instead of wrapping the row, and axe reports no serious or critical violations.
- **L2-061 AC4**: Given the revoked client had a `Running` job, when its token is revoked, then the job runs to its end, and the Jobs page still shows the client's name on it.
- **L2-063 AC7**: Given the Jobs page filtered to `Running`, when the owner selects a job, then its page opens at `/jobs/<id>` with its title, status, actions, facts, live output and result; when they select **Jobs**, then the list shows again, still filtered to `Running`; and given the job does not exist, then the page reads "Job not found", as today.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-063 Implemented; L2-061 Implemented (AC4); L2-036 (the row's client and **Sent by**), L2-038 (the job's own page), L2-055 AC4 (side by side from 992 px on the page) and AC6 (drawers only), L2-056 (the page in the keyboard and axe checks)
- [x] 2. Journeys updated at start — J19 stays 19 days; 32% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — designed in [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) and [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V); the design gap is closed in Job Detail: live output, Runs after, Waiting on it, Result, Branch, Head commit, the Prompt, the failure message and the `cancelling` and `cancel-failed` states
- [x] 4. HTML mocks match the design (UI) — `docs/mocks/pages/job/*` (13 states) replace `dialogs/job-detail`; `pages/factory/clients` and `sender-no-results`; Cancel job opens over the page. Differences in the mocks README: History kept, **Sent by** wraps its kind
- [x] 5. Design system updated (UI) — new `page-layout`; `output-log` boxed; `job-list` sender; the toolbar's **Sent by**; icons `terminal` and `app-window`; the drawer page no longer shows a job
- [x] 6. Detailed design written — [web-ui/job-detail](../detailed-designs/web-ui/job-detail/README.md) (now the job page) and [web-ui/job-board](../detailed-designs/web-ui/job-board/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `ClientJobDisplayTests.cs` (5 tests, two nodes for AC1) failed first with no `client` in the jobs list; the app, library and Playwright specs for the row, the filter, the page, AC6 and AC7 failed first on the missing sender and page
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The page replaces the drawer because the Tutti App design opens a job on its own page. Its address can be bookmarked and shared on this computer.
- Decisions made while building it:
  - The **Sent by** choices join the clients on listed jobs (by their newest name) with this computer's tokens that are not revoked, so "Nothing from Invoice bot right now." can be reached; the filter itself still shows only when a listed job came from a client (AC5).
  - `kind` is `web` when the token had allowed origins when the job was sent, else `cli`; it is stored with the job, so peers show the same.
  - On the page "· command line" drops to a second line when it does not fit beside the name; Magic Patterns cuts the name instead.
