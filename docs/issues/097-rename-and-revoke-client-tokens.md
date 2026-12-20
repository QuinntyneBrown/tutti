# 097 — Rename and revoke client tokens

**Status:** Open · **Type:** Slice · **Journey:** J18 · **Effort:** 2 days

Epic: [094 — Client tokens](094-epic-client-tokens.md)

## Goal

The owner renames a client token, or revokes it so the program using it stops at once. Jobs it already sent keep running.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-061](../specs/L2.md#l2-061-rename-and-revoke-client-tokens) — Rename and revoke client tokens (AC1-AC6)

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
- **L2-061 AC4**: Given the revoked client had a `Running` job, when its token is revoked, then the job runs to its end, and the Jobs page still shows the client's name on it.
- **L2-061 AC5**: Given an unknown token ID, when it is renamed or revoked, then the response is `404`; given the request carries a client token, then the response is `403`; given a revoked token, when it is renamed, then the response is `409`.
- **L2-061 AC6**: Given keyboard-only use, when the owner renames and revokes a token, then every control can be reached, focus is always visible, the dialog returns focus to the drawer, and the drawer returns focus to the client's row when it closes.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — designed in [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy); confirm it against the acceptance tests
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Revoked tokens stay listed, as the design shows, so the owner can see what stopped working and when. They no longer count toward the limit of 50.
