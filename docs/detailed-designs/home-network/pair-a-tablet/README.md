# Pair a tablet

## Overview

The owner opens [tablet mode](../../web-ui/tablet-mode/README.md) on a tablet that is not the computer Tutti runs on, such as the one on an exercise bike. They pair it once: Settings, Network shows a code, and the tablet asks for it. After that the tablet has a session of its own. It works only on the home network, only while [home network access](../lan-access/README.md) is on, and only for what tablet mode does.

- **pairing code** — six random digits that work once, for 5 minutes
- **tablet cookie** — `__Host-Tutti-Device`, 32 random bytes that say which paired tablet this is
- **device kind** — `owner` (this computer), `paired` or `new`, which the node writes into the page

## Description

### Gateway

`handleNetworkRequest` in `scripts/lib/gateway.mjs` lets more of a device's requests through when they carry no client token:

- `GET` and `HEAD` outside `/api/`: the page and its files;
- `POST /api/pairing`;
- every request with a tablet cookie. The node decides whether the cookie is right.

Every other request under `/api/` still gets `401`, and everything else `403`. The gateway forwards only cookies whose name starts with `__Host-Tutti`, and passes `Set-Cookie` back. A request with a client token works as before, without cookies both ways. The home network mark, the peer check and the check of `Origin` don't change.

### Node

- `PairedTablets` (`Clients/PairedTablets.cs`) keeps the tablets in the table `paired_tablets`: id, name, SHA-256 hash of the cookie, the day it was paired and the last use. It keeps the current code in memory only. `Pair` compares the code in constant time, counts wrong ones and ends the code after five. Each tablet has a cancellation token that ends its open requests when it is removed, or when home network access is turned off.
- `HomeNetworkGuard` sorts what the gateway marks as from the home network. With a client token nothing changes. With a right tablet cookie, the session cookies stay, the request ends when the tablet's token does, and `TabletRoutes` says whether the route is allowed. Otherwise the request loses its cookies, and only the page, its files and `POST /api/pairing` are left.
- `TabletRoutes` (`Clients/TabletRoutes.cs`) lists what tablet mode calls. `PUT /api/node/settings` is allowed only when its body has the property `accepting` and no other. An id must be a GUID, so `/api/workflows/email` doesn't pass as `/api/workflows/{id}`.
- `TabletEndpoints` has the owner's routes and `POST /api/pairing`. `LocalApiProtection` lets a pairing request pass without a CSRF token, since there is no session yet. It still checks its `Origin`.
- `AppShell` replaces the device kind in `index.html`. It issues a session to the owner and to a paired tablet, and renews the tablet cookie there. A new device gets neither.

The tablet cookie is `Secure`, `HttpOnly`, `SameSite=Lax` and lasts 400 days, the longest a browser allows. `Lax` lets the page open from the home screen or a link. The session cookies stay `Strict`, and the CSRF check protects every change. The session of a tablet works only beside its tablet cookie, because the node drops all cookies of a device without one.

### App

- `core/this-device.ts` reads the device kind from the page. `main.ts` starts `PairTablet` for a new device, and the app for the others.
- `PairTablet` (`pairing/pair-tablet/`) asks for the code. A right one opens `/tablet`.
- A paired tablet gets only the routes under `/tablet`, and a page that says so when the computer is in no factory. `PairedTablet` (`core/paired-tablet.ts`) loads the page again when the node answers `401`. It asks the node as soon as the event stream ends, so a removed tablet shows the page for the code within seconds.
- Setup names the computer instead of offering **Standard view**.
- `TabletsSection` (`pairing/tablets-section/`) is the **Tablets** part, over `TabletsStore`. It follows the realtime scope `tablets`.

The library gains `tutti-pairing-code`, the `action` of a row in the access list, and the `code` input of `tutti-text-field`.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-304`](../../../specs/L2.md) | [`L1-033`](../../../specs/L1.md), [`L1-023`](../../../specs/L1.md) | A tablet on the home network is paired once with a code, then has tablet mode and nothing else, until it is removed. |
| [`L2-076`](../../../specs/L2.md) | [`L1-023`](../../../specs/L1.md) | Everything else from the home network still needs a client token. |
| [`L2-047`](../../../specs/L2.md) | [`L1-014`](../../../specs/L1.md) | A session from the home network works only on a paired tablet. |

## Diagrams

![System context — Pair a tablet](diagrams/c4-context.png)

![Class structure — Pair a tablet](diagrams/class.png)

![Pairing a tablet](diagrams/sequence.png)

![Removing a tablet](diagrams/sequence-remove.png)

## Notes

- A paired tablet can start agents that run without a sandbox, as the owner can. Whoever holds the unlocked tablet can too. The owner accepted this for the home network.
- Five wrong codes end a code, so anyone on the home network can end one. The owner then makes another.
- The tablet should trust Tutti's certificate first ([device trust](../device-trust/README.md)). Without it, the browser warns, and keeping the screen on and speech may not work.
- The name and the number of an address are different sites to a browser. A tablet that was paired at `https://<name>.local:7443` asks for a code again at `https://192.168.1.24:7443`.
