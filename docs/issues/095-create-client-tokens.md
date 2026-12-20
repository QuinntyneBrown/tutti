# 095 — Create and name client tokens in Settings

**Status:** Open · **Type:** Slice · **Journey:** J18 · **Effort:** 3.5 days

Epic: [094 — Client tokens](094-epic-client-tokens.md)

## Goal

From **Clients & network** in the factory page's header, the owner opens the Clients section of a new Settings page, creates a client with **New client**, names it, copies its token once, and sees it in the table.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-059](../specs/L2.md#l2-059-create-and-name-client-tokens) — Create and name client tokens (AC1-AC8)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/clients/client-tokens/README.md`
- Magic Patterns, [Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=jZ2Uged67cfRi82E3uhKt7) design: the [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy) screen (states `default`, `loading`, `error`; clients `none`, `one`, `many`; overlays `new-client` and `new-token` with `busy`, `invalid` and `failed`), and the **Clients & network** button in the [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK) header. The page shell with its section list is `SettingsShell` in the shared parts.

## Depends on

- [052 — Node settings drawer](052-node-settings-drawer.md)
- [007 — Protect the local API](007-protect-local-api.md)
- [006 — Local durable storage and node identity](006-local-storage-and-identity.md)

## Scope

- A `client_tokens` table in the node database: ID, name, SHA-256 hash, prefix, created, last used and revoked times.
- `GET` and `POST /api/client-tokens` as owner routes: the UI session and CSRF token are required, and a client token gets `403`.
- Tokens made from a cryptographic random source; the whole token is returned only by `POST`, and never stored or logged.
- A Settings page at its own address with the sections **Clients** and **Network** (Network fills in with [115](115-home-network-access.md)), opened by **Clients & network** in the header; the **This computer** drawer stays as it is.
- The Clients section: **New client**, the table (name with prefix and web origin count, created, last used, status **Active** or **Never used**), and its loading, empty and error states.
- The New client dialog (name, **Create token**, "Creating…") and the token dialog ("Token for “<name>”", the token, **Copy**, the warning and **I've stored it**).
- New components (the Settings page shell, the table, a copy button) go into `@tutti/components` with the design system.

## Out of scope

- Using a token: [096](096-sign-in-with-a-client-token.md).
- Renaming and revoking: [097](097-rename-and-revoke-client-tokens.md).
- Web app origins: [117](117-cors-per-client-token.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-059 AC1**: Given no client tokens, when the owner opens **Clients & network**, then the Clients section reads "No clients yet" and shows **New client**.
- **L2-059 AC2**: Given the owner selects **New client**, enters "Invoice bot" and selects **Create token**, when the token is created, then the dialog "Token for “Invoice bot”" shows the whole token once with **Copy** and "This token won't be shown again.", and after **I've stored it** the table shows "Invoice bot" with its prefix (`tutti_Ab3d…`) and "no web origins", its creation date, last used "Never", and the status **Never used**.
- **L2-059 AC3**: Given a client named "Invoice bot", when the owner creates "invoice BOT", then the response is `409` and the name field reads "A client with this name already exists"; given an empty name, then the field reads "Give the client a name." and no request is sent; given a 65-character name, then the response is `400` and no token is created.
- **L2-059 AC4**: Given a token was created, when the node's database, logs, ledger and the `GET /api/client-tokens` response are searched for it, then it is found in none of them.
- **L2-059 AC5**: Given a request that carries a client token, when it calls `GET` or `POST /api/client-tokens`, then the response is `403`.
- **L2-059 AC6**: Given 50 active tokens, when the owner creates another, then the response is `409` with "This computer already has 50 client tokens. Revoke one first."
- **L2-059 AC7**: Given the node does not answer, when the Clients section loads, then it reads "Couldn't load clients" with **Try again**.
- **L2-059 AC8**: Given a viewport under 576 px, when the Clients section and the token dialog are shown in either theme, then nothing scrolls sideways, each row keeps the name and status with "Never used" or "Used <time>" under the name, the token wraps inside its box, **Copy** stays visible, and axe reports no serious or critical violations.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [ ] 3. Magic Patterns design confirmed (UI) — designed in [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy) and [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK); confirm it against the acceptance tests
- [ ] 4. HTML mocks match the design (UI)
- [ ] 5. Design system updated (UI)
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- A token belongs to the computer that made it. A client always talks to that computer; its jobs still run anywhere in the factory.
- The design shows sample tokens as `tt_…`; the specs keep `tutti_…`, which is easier to recognise when one leaks and is what the redaction rule looks for. The mocks use `tutti_`.
- Test by hand: open **Clients & network**, create "Invoice bot", copy the token, select **I've stored it**, and check the table.
