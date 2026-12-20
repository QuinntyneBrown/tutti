# Client sign-in

## Overview

A client program proves who it is by sending its token on every request as `Authorization: Bearer <token>`. The node checks the token, puts the client on the request, and lets the request reach only the client routes. It needs no cookie and no CSRF token, because a browser never sends that header by itself. Tutti decides by the token alone: it ignores `User-Agent` and anything else a program says about itself.

- **client request**: an `/api` request with an `Authorization` header. It is a client request even if it also carries the owner's session cookie.
- **client route**: a route a client token may call. For now this is `GET /api/client`. The client's job routes come with issues 098, 104 and 108.
- **failed check**: a request whose token is missing from the database, revoked, malformed, or not sent as `Bearer`.

## Description

- **`ClientAuthentication`** (`backend/src/Tutti.Node/Security/ClientAuthentication.cs`) is middleware that runs right after `LocalApiProtection`. It handles only `/api` requests that carry an `Authorization` header.
  1. If `SignInLimiter` has locked the caller's address, it answers `429` with `Retry-After`, even for a valid token.
  2. It reads `Bearer <token>` and calls `ClientTokenStore.Authenticate`.
  3. On a failed check it counts a failure for the address and answers `401` with `WWW-Authenticate: Bearer realm="tutti", error="invalid_token"` and "This token is not valid. Ask the owner of the computer for a new one."
  4. Otherwise it puts the client on the request (`HttpContext.Client()`) and calls `Touch`. When `Touch` writes the time, it publishes the `client-tokens` scope.
  5. A route outside `ClientRoutes` answers `403` "Client tokens can't use this route". Any other request goes on to its endpoint.
- **`LocalApiProtection`** still checks the Host of every request. It skips the Origin and CSRF checks for a mutating request that carries an `Authorization` header, and leaves that request to `ClientAuthentication`.
- **`ClientTokenStore.Authenticate`**:
  - It refuses anything that is not `tutti_` followed by 43 base64url characters.
  - It selects the active rows with the token's prefix and compares SHA-256 hashes with `CryptographicOperations.FixedTimeEquals`, so the time taken says nothing about how close a guess was.
  - **`Touch`** writes `last_used_at` only if it is empty or more than a minute old. This keeps the database quiet under a busy client.
- **`SignInLimiter`** keeps the failure times of each address in memory. When 10 failures fall within 60 s, it locks the address for 60 s and clears its failures. It tracks at most 10,000 addresses; past that, it first drops the ones that are neither locked nor recently failed.
- **`ClientRoutes`** is the allowlist. It holds method and path patterns, and `{id}` matches one segment. Issues 098, 104 and 108 add their job routes here.
- **`GET /api/client`** (`Api/ClientEndpoints.cs`) answers `{ id, name }` for the signed-in client. Without a client it answers `401` with `WWW-Authenticate: Bearer realm="tutti"`. The owner's session is not a client.
- **Redaction**: the `Redactor` masks `tutti_` followed by 43 base64url characters in agent output and in every log message. No code path logs the `Authorization` header.
- **Frontend**:
  - `ClientTokensStore` reloads quietly when the `client-tokens` scope changes, so an open Settings page shows the client as used "just now". It also reloads after the event stream reconnects.
  - "just now" is lower case, like "2 min ago".

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-060`](../../../specs/L2.md#l2-060-sign-in-with-a-client-token) | [`L1-020`](../../../specs/L1.md#l1-020-client-programs-and-tokens) | A client signs in with `Authorization: Bearer <token>`. It reaches only the client routes and gets `401` without a valid token. 10 failed checks a minute from one address give `429`. `lastUsedAt` is written at most once a minute. Tokens are redacted. |
| [`L2-047`](../../../specs/L2.md#l2-047-local-api-protection) | [`L1-014`](../../../specs/L1.md#l1-014-security) | A request with a client token skips the CSRF and Origin checks. The UI session keeps them. |
| [`L2-048`](../../../specs/L2.md#l2-048-secrets-and-credentials-stay-local) | [`L1-014`](../../../specs/L1.md#l1-014-security) | The redaction rules mask client tokens. |

## Diagrams

### System context

Only the token decides who a client is. The owner sees each client's use in Settings.

![System context — Client sign-in](diagrams/c4-context.png)

### Components

Sign-in sits between the existing local protection and the endpoints, so no endpoint has to know about tokens.

![Components — Client sign-in](diagrams/c4-component.png)

### Class structure

The client travels on the request, so later client routes read it the same way `GET /api/client` does.

![Class structure — Client sign-in](diagrams/class.png)

### A request with a token

The lock-out is checked before the token, so a guesser learns nothing more once locked.

![A request with a token — Client sign-in](diagrams/sequence-sign-in.png)
