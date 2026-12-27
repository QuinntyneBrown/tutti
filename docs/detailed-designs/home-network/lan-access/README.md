# Home network access

## Overview

The owner turns on home network access in the Network section of Settings. A phone, tablet or computer on the home Wi-Fi then calls Tutti at `https://<name>.local:7443`, the address the section shows, with a client token. The gateway's network listener (L2-075) lets devices on the home network connect only while the switch is on. It passes on only `/api/` requests that carry a token, and marks them as coming from the home network. The node then treats each such request as a client's, never the owner's. Nothing from the internet or another network gets through, and nothing does while the switch is off. The node itself still listens only on loopback (L2-042), and `https://tutti.local` still answers only this computer.

- **home network** — the subnet of the interface that holds the Mac's home network address: its IPv4 subnet, and IPv6 link-local or unique-local addresses on that link
- **the switch** — `home-network.json` in the node's data folder, `{"homeNetwork": true}` or `false`; missing means off
- **the home network mark** — `Tutti-Network: home` and `X-Forwarded-For: <device>`, which only the gateway sets

## Description

- **Network section** (`settings/network-page`, `core/home-network.ts`) — `/settings/network` is the Settings page's second section. It shows the **Address**, `https://<name>.local:7443`, in an address field with **Copy address**, and the fallback line with the Mac's IP address. With no network it shows "No address yet". Under **Who can connect**, an access list has the **Home network** switch and **Internet**, "Refused". The switch shows the wanted state at once, then "Turning on…" (dimmed, `aria-busy`, presses ignored, focus kept), then "Saved. Home-network access is on." If saving fails, it goes back and a toast says so. The section has loading and error states. The new library parts are `section[tutti-settings-section]`, `tutti-address-field`, `ul[tutti-access-list]` and `li[tutti-access-item]`.
- **Owner routes** (`Api/NetworkEndpoints.cs`) — `GET /api/node/network` returns `{ hostname, address, port, wifi, homeNetwork }`. `PUT /api/node/network` takes exactly `{ homeNetwork: true | false }`; anything else gets `400` with the field's error. Both use `RequireOwner`: a client token gets `403`, and no session gets `401`.
  - `HostNetwork` reads the Mac's network details the way the gateway does, through the process and interface seams (ADR 0001):
    - the name, from `scutil --get LocalHostName` in lower case;
    - the address, from the first `en*` interface with a private IPv4 address, so the address shown is the one in the certificate;
    - the Wi-Fi's name, from `ipconfig getsummary`. macOS redacts it for apps without Location access, and the section then says "on your home network".
  - `HomeNetworkStore` writes the switch whole (a temp file, then a move) and logs "Home network access turned on/off".
- **Gateway** (`scripts/lib/home-network.mjs`, `gateway.mjs`) — for every connection to port 7443 that is not from this computer, the gateway reads the switch and calls `acceptsPeer`:
  - an IPv4 peer must be private and in the subnet of the interface holding the home network address;
  - an IPv6 peer must be link-local on that link (a zone that names another interface is refused), or unique-local in one of that interface's prefixes.

  Every other connection is destroyed in the `connection` event, before the TLS handshake (AC2, AC4). Port 443 and port 80 still accept loopback only (AC5).

  For a device's request, `handleNetworkRequest` answers:
  - `403` outside `/api/`;
  - `401` with `WWW-Authenticate: Bearer realm="tutti"` with no `Authorization: Bearer` and no `access_token`.

  [Pair a tablet](../pair-a-tablet/README.md) (L2-304) adds three exceptions: the page itself, `POST /api/pairing` and requests with a tablet cookie.

  Everything else is proxied as the app host's requests are. The gateway drops the request's `Tutti-Network` header and cookies, sets `Tutti-Network: home` and `X-Forwarded-For` to the device's address (AC6), and drops `Set-Cookie` from the answer. A request from this computer has any mark it sent removed.
- **Node** (`Security/HomeNetworkGuard.cs`) — the first middleware. A request marked `home` has its cookies removed, so `LocalSession` never sees a session, and a `Set-Cookie` is never sent. It gets `403` outside `/api` and `401` without a token. `ClientAuthentication` then allows the client routes only (L2-060). The sign-in limiter counts failures per device, by `X-Forwarded-For`, not per gateway. So one device's bad tokens do not lock out every other device or this computer.
- **Installer** — `install.sh` copies `home-network.mjs` beside the gateway. The gateway's LaunchAgent sets `TUTTI_NETWORK_STATE` to `~/Library/Application Support/Tutti/home-network.json`, the node's data folder.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-076`](../../../specs/L2.md#l2-076-client-calls-from-the-home-network) | [`L1-023`](../../../specs/L1.md#l1-023-client-access-from-the-home-network) | Off until the owner turns it on; with it on, devices on the home network reach the client routes with a token. The internet and other networks are closed before TLS; there is no session or owner route from the home network; and the Network section has the address, the switch and their states. |
| [`L2-042`](../../../specs/L2.md#l2-042-local-web-host) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | The node still listens only on loopback. |
| [`L2-047`](../../../specs/L2.md#l2-047-local-api-protection) | [`L1-014`](../../../specs/L1.md#l1-014-security) | The node trusts the gateway's home network mark, and accepts a UI session from the home network only from a paired tablet (L2-304). |

## Diagrams

### System context

![System context — Home network access](diagrams/c4-context.png)

### Class structure

![Class structure — Home network access](diagrams/class.png)

### A phone sends a job

![A phone sends a job — Home network access](diagrams/sequence.png)

### The owner turns home network access on

![The owner turns home network access on — Home network access](diagrams/sequence-switch.png)

## Notes

- The gateway reads the switch for each connection rather than watching it. Reading a few bytes costs less than a TLS handshake, and a change applies to the next connection, well within 1 s.
- The mark is a header because the node only ever sees the gateway's loopback connection. A process on this Mac that sets the mark itself only gives up its own rights.
- Copy keeps its visible label "Copy", and its name is "Copy address" (WCAG 2.5.3 Label in Name). The Copy button gained `name` for this.
- A check from a real phone on the home Wi-Fi is the owner's to make; see [115](../../../issues/115-home-network-access.md).
