# Web app origins per client token (CORS)

## Overview

A web app is a page in a browser on another origin, such as `https://kitchen.local:5173`. The browser lets its script read Tutti's answers only when Tutti says that origin may (CORS). The owner lists, for each client token, the origins its web app loads from, in the client's drawer under **Allowed web origins**. A page at a listed origin can list, send and follow its own jobs with that token. No other site can, and the owner routes the app uses never answer another origin.

- **origin** — scheme, host and port, as a browser sends it in `Origin`: `http` or `https`, lower case, no default port, no path and no trailing `/`; never `*`
- **web app call** — a request under `/api/` that carries a client token (`Authorization: Bearer` or `access_token`), or a CORS preflight for one
- **preflight** — `OPTIONS` with `Origin` and `Access-Control-Request-Method`, which a browser sends before a call that carries `Authorization`

## Description

- **Gateway** (`scripts/lib/gateway.mjs`) — before this slice it refused every foreign `Origin` and rewrote the rest to its own, so a web app never reached the node. Now:
  - `hasClientToken`, `isPreflight` and `isWebAppCall` name a web app call. A token can't come with a cookie: the gateway drops cookies from every web app call and every home-network request.
  - **On `tutti.local`** a foreign origin still gets `403`, unless the request is a web app call. A web app call goes to the node with its `Origin` kept (`proxyToApi(…, { webApp: true })`). The UI's own origin is still rewritten, so the session rules (L2-047) see what they saw before.
  - **On the network name** (port 7443) the same holds. A device's preflight has no token, because browsers never send credentials in one. So the home network's no-token `401` lets a preflight through, which is then marked `Tutti-Network: home` as usual.
- **Node** (`Clients/ClientTokens.cs`, `Api/ClientTokenEndpoints.cs`, `Security/WebOrigins.cs`)
  - **Storage.** `client_tokens.allowed_origins` holds a JSON list. `ClientTokenStore.NormalizeOrigin` lowercases the origin and drops a default port and a trailing `/`. It refuses anything without `http`/`https` and a host, and anything with a path, query, fragment, user info or `*`. `Create(name, origins)` and `Update(id, name?, origins?)` store the list; `Rename` keeps the origins.
  - **API.** `POST` and `PATCH /api/client-tokens` take `allowedOrigins` (owner routes). Errors are keyed as the drawer shows them:
    - not a list: "Send the origins as a list." (`allowedOrigins`)
    - more than 10: "Use at most 10 origins." (`allowedOrigins`)
    - a bad origin: "Enter an origin like https://kitchen.local:5173 — scheme and host, no path." (`allowedOrigins[i]`)
    - an unknown property: `400`
    - a `PATCH` with neither field: "Send a name or allowed origins."
    
    Origins are deduplicated after normalizing.
  - **`WebOriginPreflight`**, before client sign-in. It answers a preflight whose `Origin` is not the node's own:
    - `204` with `Access-Control-Allow-Origin` (that origin), `-Methods: GET, POST`, `-Headers: Authorization, Content-Type, Idempotency-Key, Last-Event-ID`, `-Max-Age: 600` and `Vary: Origin`, if the route is a client route (`ClientRoutes.Allows`) for the method asked and any active token lists the origin. A preflight carries no token, so the node can't yet tell whose web app it is.
    - `403` without CORS headers otherwise.
  - **`ClientAuthentication`** handles generic 401 and 429 responses before there is a client identity. For a Bearer request, check the same route, method and active-origin rules as preflight. Vary by Origin and expose only Retry-After on eligible errors. Never apply this rule to successful calls, permission denials, cookies, or owner routes. Removing the last active grant also ends access to these errors.
  - **`WebOriginCheck`**, after client sign-in. For a client call with a foreign `Origin`, the signed-in token's own list must contain it, or the answer is `403` "This web app's address is not allowed for this token. Add it in Tutti's Settings.". If the list contains it, the answer gains `Access-Control-Allow-Origin`, `Vary: Origin` and `Access-Control-Expose-Headers: Location, Idempotency-Replayed, Retry-After`. Owner routes are refused before this step (L2-059), so they never carry CORS headers.
  - **Nothing is cached.** Both checks read the tokens on each request, so an origin added or a token revoked counts from the next request. No answer carries `Access-Control-Allow-Credentials`.
  - **`HomeNetworkGuard`** exempts preflights from its no-token `401`.
- **Drawer** (`settings/client-drawer`): **Allowed web origins** sits under **Name**. It has a hint, the `tutti-entry-list` of origins, and **Add origin**.
  - `normalizeOrigin` (in `core/client-tokens.ts`) checks an origin as the node does. A bad one shows the rule under the field, marks it invalid and keeps what was typed. An 11th shows "Use at most 10 origins.". An origin already listed is added once.
  - **Save changes** sends `{ name, allowedOrigins }` in one `PATCH`, as Magic Patterns has it. The node's own refusal of an origin shows under the field.
  - Each time the drawer opens it starts from the saved list.
  - The table's "<n> web origins" (L2-060) reads the list the `PATCH` returns.
- **Library** (`@tutti/components`): `tutti-entry-list` is new, matching the design system's Entry list.
  - It shows a bordered list of mono values, each with an icon button named "Remove <value>", then a labelled field with help or error and **Add**.
  - It only asks: `add` with the trimmed draft (Add or Enter, which never submits the form) and `remove`. Its parent decides and calls `clear()`.
  - After a removal, focus moves to the next remove button, or to the field, and a polite live region says "Removed <value>".

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-078`](../../../specs/L2.md#l2-078-web-app-origins-per-client-token-cors) | [`L1-023`](../../../specs/L1.md#l1-023-client-access-from-the-home-network) | Each token's 0-10 origins, set in the drawer and by the API. A preflight passes for an origin any active token lists; a call passes only for its own token's origins, with the headers above; everything else gets `403`. Owner routes have no CORS headers. |
| [`L2-061`](../../../specs/L2.md#l2-061-rename-and-revoke-client-tokens) | [`L1-020`](../../../specs/L1.md#l1-020-client-programs-and-tokens) | The drawer gains **Allowed web origins**; **Save changes** saves the name and the origins together. |
| [`L2-047`](../../../specs/L2.md#l2-047-local-api-protection) | [`L1-014`](../../../specs/L1.md#l1-014-security) | The UI session's own-origin rule does not change: a foreign origin with a cookie and no token still gets `403`. |
| [`L2-058`](../../../specs/L2.md#l2-058-local-install-at-httpstuttilocal) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | The gateway keeps a web app call's `Origin` instead of refusing it. |

## Diagrams

### System context

![System context — Web app origins per client token](diagrams/c4-context.png)

### Class structure

![Class structure — Web app origins per client token](diagrams/class.png)

### A web app lists its jobs

![A web app lists its jobs — Web app origins per client token](diagrams/sequence.png)

## Notes

- The preflight is checked against every active token because a browser sends no credentials in one. That only tells the browser it may send the real call. The real call is checked against its own token, so a page at Phone app's origin that sends Report bot's token gets `403` (AC3).
- The origins aren't secret, and an origin isn't proof of who is calling: any program can send any `Origin`. They stop another *site's* script from using a token that a browser holds. The token is still what lets a client in.
- `EventSource` can't send headers, so a web app follows a stream with `?access_token=` (L2-072). That request carries the page's `Origin` and is checked the same way.
- `WebOriginsBrowserTests` runs a real Chromium through the frontend's Playwright. A page served from one local origin lists, sends and follows a job; a page from a second origin is blocked by the browser itself. The cross-origin `EventSource` from a phone, end to end, is [129](../../../issues/129-web-app-example.md).
