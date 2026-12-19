# Local API protection

## Overview

The node's local API can start agent runs on the owner's computer with the owner's credentials, so only the UI that the node itself serves may call it. Listening on loopback (the local web host) stops other computers, but a web page open in the owner's browser could still send requests to `localhost`, directly or through DNS rebinding. This feature closes those paths: it checks the `Host` header of every request, checks the `Origin` and a per-session CSRF token on every mutating `/api` request, and adds security headers to every response, including a Content-Security-Policy that still lets Angular apply its component styles.

- **session cookie** — `__Host-Tutti`: a random 256-bit session ID, `Secure`, `HttpOnly`, `SameSite=Strict`, `Path=/`; browsers accept `Secure` cookies from `http://localhost` because it is a secure context
- **CSRF token** — the Base64url HMAC-SHA256 of the session ID under a key that exists only in the node process; delivered in the readable `__Host-Tutti-CSRF` cookie and echoed by the UI in `X-CSRF-Token`
- **mutating request** — any `POST`, `PUT`, `PATCH` or `DELETE` to `/api/*`
- **DNS rebinding** — an attack in which a hostile site's DNS name is re-pointed at `127.0.0.1`, so the browser sends the site's requests to the node with a foreign `Host` header
- **style nonce** — a random value issued with each app shell; Angular stamps it on the `<style>` elements it creates (`ngCspNonce`) and the CSP allows only styles carrying it

## Description

- **`LocalSession`** (`backend/src/Tutti.Node/Security/LocalSession.cs`) — `Issue(context)` keeps a well-formed session ID from the request or creates one, and sets both cookies. `HasValidCsrfToken(request)` recomputes the HMAC for the request's session ID and compares it with `X-CSRF-Token` in constant time. The HMAC key is generated at process start, so a restarted node rejects old tokens until the UI reloads or calls `GET /api/session`.
- **`LocalApiProtection`** (`backend/src/Tutti.Node/Security/LocalApiProtection.cs`) — middleware that runs first. It sets `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` and the base CSP `default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'` on every response. It answers `421 Misdirected Request` when the `Host` is not `localhost`, `127.0.0.1` or `[::1]` on the configured port. For a mutating `/api` request it answers `403` when an `Origin` header names any other origin, or when the CSRF token is missing or wrong. Refusals are problem-details bodies.
- **`AppShell`** (`backend/src/Tutti.Node/Hosting/AppShell.cs`) — serves `index.html` for `/` and every client-side route. It issues the session, replaces each `__TUTTI_CSP_NONCE__` placeholder with a fresh nonce, extends the CSP with `style-src 'self' 'nonce-<n>'`, and sets `Cache-Control: no-store` so a cached shell never carries a stale nonce.
- **`ShellHidingFileProvider`** — wraps the web root for the static file middleware and hides `index.html`, so the shell is always served through `AppShell`.
- **`GET /api/session`** (`NodeEndpoints`) — re-issues the cookies without reloading the page.
- **Angular** — `src/index.html` carries `<app-root ngCspNonce="__TUTTI_CSP_NONCE__">`; the build stamps the same placeholder on its script and stylesheet tags. `app.config.ts` registers `provideHttpClient(withXsrfConfiguration({ cookieName: '__Host-Tutti-CSRF', headerName: 'X-CSRF-Token' }))`, so Angular adds the token to mutating requests. The production build turns off critical-CSS inlining, whose `onload` handler the CSP would block.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-047`](../../../../docs/specs/L2.md#l2-047-local-api-protection) | [`L1-014`](../../../../docs/specs/L1.md#l1-014-security) | The local UI gets a session cookie (`__Host-Tutti`, `Secure`, `HttpOnly`, `SameSite=Strict`, `Path=/`; browsers treat `localhost` as a secure context) when it loads from the node, and a CSRF token that it must send as `X-CSRF-Token` on mutating requests. The API rejects requests whose `Host` header is not `localhost`, `127.0.0.1` or `[::1]` with the configured port (protection against DNS rebinding), and mutating requests whose `Origin` is not the node's own origin. Responses carry `Content-Security-Policy: default-src 'self'`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: no-referrer`. |

## Diagrams

### System context

The owner's browser is the only intended caller. A hostile website open in the same browser is the threat this feature defends against.

![System context — Local API protection](diagrams/c4-context.png)

### Containers

The Angular UI receives its cookies with the app shell and sends the CSRF token with every mutating API call.

![Containers — Local API protection](diagrams/c4-container.png)

### Components

Every request passes through `LocalApiProtection` before static files, the API or the app shell.

![Components — Local API protection](diagrams/c4-component.png)

### Class structure

`LocalApiProtection` and `AppShell` share one `LocalSession`; `AppShell` reads the web root through the file provider.

![Class structure — Local API protection](diagrams/class.png)

### Load the UI and make a change

The shell sets the session and CSRF cookies; Angular echoes the token on a later `POST`, which the guard accepts.

![Load the UI and make a change — Local API protection](diagrams/sequence-load-and-mutate.png)

### Refuse a rebinding or cross-site request

A foreign `Host` is refused before any route runs; a cross-site `POST` is refused for its `Origin` even if it carries a cookie (L2-047 AC2, AC3).

![Refuse a rebinding or cross-site request — Local API protection](diagrams/sequence-refusals.png)
