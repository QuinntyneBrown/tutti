# Client tokens

## Overview

A client is any outside program that sends jobs to Tutti: a build script, a command-line tool, or a web app on a phone. Tutti knows a client only by the name the owner gives its token. The owner creates a token in the Clients section of the Settings page. The node shows the whole token once and keeps only a hash of it, so the token cannot leak from the database, the logs or the ledger. Tokens belong to the computer that made them and are never sent to peers.

- **client token**: `tutti_` followed by 43 base64url characters, made from 32 random bytes.
- **prefix**: the first 4 characters after `tutti_`. The table shows it so the owner can tell tokens apart.
- **owner route**: a route only the owner can call, from the Tutti app on this computer, with its session and CSRF token.
- **active token**: a token that is not revoked. Revoking comes with issue 097.

## Description

- **Storage**: a migration adds the table `client_tokens` with `id`, `name`, `hash` (unique, lower-case hex SHA-256), `prefix`, `created_at`, `last_used_at`, `revoked_at` and `allowed_origins` (a JSON array, empty until issue 098). No column holds the token.
- **`ClientTokenStore`** (`backend/src/Tutti.Node/Clients/ClientTokens.cs`):
  - `NewSecret()` takes 32 bytes from `RandomNumberGenerator` and encodes them as base64url after `tutti_`.
  - `NormalizeName` trims a name and accepts 1 to 64 characters.
  - `Create(name)` runs under a lock. It refuses a name that an active token already has, ignoring case, and refuses a 51st active token. It then inserts the row and returns the record with the token. A revoked client's name can be used again.
  - `List()` returns every token, newest first. Revoked tokens stay listed.
- **`OwnerRoutes.RequireOwner`** (`Security/OwnerRoutes.cs`) is an endpoint filter for owner route groups.
  - A request with an `Authorization` header is a client request, so it gets `403`, even when it also carries the session cookie.
  - A request without a valid UI session gets `401`.
  - `LocalApiProtection` has already checked the Host, the Origin and, for a POST, the CSRF token.
- **`ClientTokenEndpoints`** (`Api/ClientTokenEndpoints.cs`):
  - `GET /api/client-tokens` lists `{ id, name, prefix, createdAt, lastUsedAt, revokedAt, allowedOrigins }`. Fields that are null are left out, as in the rest of the API.
  - `POST /api/client-tokens` reads `{ name }` with a 4 KiB limit and refuses unknown properties. It answers `201` with `{ id, name, prefix, token, createdAt }` and a `Location` header.
  - An empty name gets `400` "Give the client a name.", a name that is too long gets `400`, and a taken name gets `409` "A client with this name already exists". All three are under `errors.name`.
  - The limit gets `409` with the detail "This computer already has 50 client tokens. Revoke one first."
  - Nothing is logged about a token, and nothing is written to the ledger.
- **Frontend**:
  - **Clients & network** in the factory header (`TopBar` input `clients`) opens `/settings/clients`. This is a page of its own, outside the factory page. The shell leaves out the top bar there and points the skip link at `#settings-title`.
  - **`ClientsPage`** wraps its content in the library's `SettingsLayout`. It loads the tokens through `ClientTokensStore` and shows the loading, empty ("No clients yet"), error ("Couldn't load clients", with **Try again**) and table states.
  - Each table row shows the name, the prefix, the number of web origins, the creation date, the last use and a `TokenStatus` (**Active**, **Never used**, **Revoked**).
  - The Created column shows from 768 px and Last used from 576 px. Below 576 px, "Used <time>" or "Never used" shows under the name.
  - **`NewClientDialog`** refuses an empty name without a request. It puts a `400` or `409` name error under the field. Any other failure shows above the footer, and the name the owner typed stays in the field.
  - **`ClientTokenDialog`** holds the only copy of the token. It shows **Copy** (the library's `CopyButton`) and the warning. **I've stored it** turns into **Done** once the token is copied. Closing the dialog forgets the token.
- **Limits**:
  - The Settings page has only the Clients section until issue 115 adds Network.
  - Renaming, revoking and the client drawer come with issue 097, allowed origins with 098, and signing in with a token with 096.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-059`](../../../specs/L2.md#l2-059-create-and-name-client-tokens) | [`L1-020`](../../../specs/L1.md#l1-020-client-programs-and-tokens) | The owner names a client and gets its token once. The node keeps only a hash. Names are unique among active tokens, and a computer holds at most 50 active tokens. Owner routes refuse client tokens. |

## Diagrams

### System context

The token leaves the node only once, to the owner, who passes it to the program.

![System context — Client tokens](diagrams/c4-context.png)

### Components

The owner-route filter sits behind the existing local API protection, so the CSRF and Origin rules still apply.

![Components — Client tokens](diagrams/c4-component.png)

### Class structure

The store returns either a token or the reason it was refused, so the endpoint maps each refusal to its answer.

![Class structure — Client tokens](diagrams/class.png)

### Creating a client

The token exists in plaintext only in the `201` response and the token dialog.

![Creating a client — Client tokens](diagrams/sequence-create.png)
