# 097 — Rename and revoke client tokens

**Status:** Completed · **Type:** Slice · **Journey:** J18 · **Effort:** 2 days

Epic: [094 — Client tokens](094-epic-client-tokens.md)

## Goal

The owner renames a client token, or revokes it so the program using it stops at once. Jobs it already sent keep running.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-061](../specs/L2.md#l2-061-rename-and-revoke-client-tokens) — Rename and revoke client tokens (AC1-AC3, AC5, AC6; AC4 moved to [099](099-jobs-page-shows-client.md))

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/client-tokens/README.md` (rename and revoke)
- Magic Patterns: the [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy) screen, overlays `client` (the drawer, also for a revoked client) and `revoke`, with `busy` and `failed`, and the toasts `saved` and `revoked`.

## Depends on

- [096 — Sign in with a client token](096-sign-in-with-a-client-token.md)

## Scope

- `PATCH` and `DELETE /api/client-tokens/{id}` as owner routes.
- Revocation applies to the next request: no cache keeps a token valid for more than 1 s.
- The client drawer, opened from a row: token prefix, created, last used, a **Name** field, **Save changes** and **Revoke token**; for a revoked client, its revoked date, the note and **Close**.
- The Revoke dialog, the toasts "Changes saved" and "Token revoked", revoked rows kept in the table with the status **Revoked** and the count "<n> active tokens · <m> revoked".

## Out of scope

- Closing a revoked token's open streams: [108](108-job-event-stream.md) AC7, when streams exist.
- No callbacks for a revoked client: [111](111-signed-callbacks.md) AC7.
- The **Allowed web origins** part of the drawer: [117](117-cors-per-client-token.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-061 AC1**: Given the owner renames "Invoice bot" to "Billing bot" in its drawer, when they select **Save changes**, then the table shows "Billing bot", the toast "Changes saved" appears, the same token still signs in, and `GET /api/client` returns "Billing bot".
- **L2-061 AC2**: Given the owner selects **Revoke token**, when the confirmation dialog shows, then it is titled "Revoke “Invoice bot”?" and reads "Invoice bot stops working at once: every request it sends with this token is refused. Jobs it already sent keep running."; **Keep token** closes it, and the token is revoked only after the owner selects **Revoke token**.
- **L2-061 AC3**: Given a token is revoked, when it is used 1 s later, then the response is `401` with `error="invalid_token"`, the table shows it as **Revoked** with today's date, and the toast "Token revoked" appears.
- **L2-061 AC4**: moved to [099](099-jobs-page-shows-client.md). Jobs don't carry their client until [098](098-clients-submit-and-see-own-jobs.md), so the Jobs page can't show it before 099.
- **L2-061 AC5**: Given an unknown token ID, when it is renamed or revoked, then the response is `404`; given the request carries a client token, then the response is `403`; given a revoked token, when it is renamed, then the response is `409`.
- **L2-061 AC6**: Given keyboard-only use, when the owner renames and revokes a token, then every control can be reached, focus is always visible, the dialog returns focus to the drawer, and the drawer returns focus to the client's row when it closes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-061 is Partial: AC4 moved to [099](099-jobs-page-shows-client.md), since jobs carry their client only from [098](098-clients-submit-and-see-own-jobs.md)
- [x] 2. Journeys updated at start — J18 stays 7.5 days and reaches 100% with this issue
- [x] 3. Magic Patterns design confirmed (UI) — [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy) overlays `client` and `revoke`, with `busy` and `failed`, and the toasts `saved` and `revoked` match AC1-AC3 and AC6
- [x] 4. HTML mocks match the design (UI) — `dialogs/client` (default, busy, invalid, failed, revoked), `dialogs/revoke-client` (default, busy, failed), `notifications/client-toast` (saved, revoked); the Clients page gains name buttons, the Manage column, a revoked row and the note. Intentional difference: the drawer leaves out **Allowed web origins** until [117](117-cors-per-client-token.md)
- [x] 5. Design system updated (UI) — the drawer page shows a destructive action at the footer's start; `components.css` gains the Clients page's name button, Manage column, revoked row and note, and the status column widens to 10rem from 992 px for the revoked date
- [x] 6. Detailed design written — [clients/client-tokens](../detailed-designs/clients/client-tokens/README.md): rename, revoke, the drawer and dialog, and the sequence "Revoking a client"
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `ClientTokenManageTests.cs` (8 tests; 5 failed for want of the routes, the others already held through the CSRF check and the client-route allowlist), 8 Clients page specs (all failed first), axe on the drawer, the revoked drawer and the Revoke dialog, and the keyboard test for AC6
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Revoked tokens stay listed, as the design shows, so the owner can see what stopped working and when. They no longer count toward the limit of 50.
- Decisions made while building it:
  - Renaming to the same name with different case is allowed; renaming a revoked token gets `409` "This token was revoked. It can't be changed."
  - Revoking twice is not an error: it answers `200` and keeps the first date.
  - Creating, renaming and revoking publish the `client-tokens` scope, so a second open Settings page follows.
  - A rename with the name unchanged still sends the request and shows "Changes saved", as the design does.

