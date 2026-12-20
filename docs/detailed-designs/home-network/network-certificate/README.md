# Certificate for the Mac's network name

## Overview

A phone or another computer on the home network cannot reach `https://tutti.local`: that name points at `127.0.0.1` and only means "this Mac". It can reach the Mac by its own Bonjour name, such as `quinns-mac.local`, or by its address on the home network. So the gateway answers `https://<name>.local:7443` and `https://<address>:7443` too, over a certificate that names them, issued by the same local certificate authority as `tutti.local` (L2-058). The Mac's name and address change: the owner renames the Mac, or the router hands out another address. The gateway notices within a minute and serves a new certificate without a restart. This slice serves the new names to this Mac only; calls from other devices arrive with [115](../../../issues/115-home-network-access.md).

- **network name** — the Mac's Bonjour local host name, as `scutil --get LocalHostName` gives it, in lower case; answered as `<name>.local`
- **home network address** — the Mac's private IPv4 address (10/8, 172.16/12, 192.168/16), Wi-Fi or Ethernet (`en*`) first
- **network certificate** — `network.pem` and `network-key.pem` in Tutti's TLS folder: `tutti.local`, `<name>.local` and the address in `subjectAltName`, `serverAuth`, RSA 2048, SHA-256, 825 days
- **network listener** — the gateway's third listener, on `TUTTI_NETWORK_PORT` (7443)

## Description

- **`installer/macos/local-ca.sh`** — `ensure_local_ca` makes the CA once (it was part of `ensure_local_cert`). `issue_network_cert <tls-dir> <hostname> <name> [<address>]` makes a key and a certificate beside the old pair and moves both into place only once both are made, so a failed issue leaves the old pair. It uses `-extfile`, which macOS's LibreSSL and OpenSSL both take.
- **`scripts/lib/network-cert.mjs`** — `readNetwork()` runs `scutil` and picks the address from `os.networkInterfaces()` (`pickAddress`). `certificateCovers(pem, names, now)` reads the certificate with `X509Certificate`: it covers the names when every DNS name and the address are in `subjectAltName` and it does not expire within 30 days. `createCertificateKeeper` holds what is served; `check()` reads the name and address, issues a new certificate when the one on disk does not cover them, and calls `onChange` with it.
- **`scripts/lib/gateway.mjs`** — with `TUTTI_TLS_DIR` set, `startGateway` checks the certificate before it listens, so a missing or expiring one is issued at start (AC5), and serves it on the `tutti.local` listener (443) and the network listener (7443). Every 15 s (`NETWORK_CHECK_MS`) it checks again; on a change it calls `setSecureContext` on both listeners and tells the network handler the new name and address (AC3, AC4). `handleNetworkRequest` answers only `<name>.local` and the address (`421` otherwise), refuses an `Origin` other than the address the request came to (`403`), and proxies as the app host does: `Host` and `Origin` become the node's loopback authority, so its DNS-rebinding and CSRF checks (L2-047) hold. The network listener binds the wildcard address like the others and drops a connection unless it comes from loopback or one of the Mac's own addresses.
- **Installer** — `install.sh` copies `network-cert.mjs` and `local-ca.sh` beside the gateway; `render_gateway_plist` sets `TUTTI_TLS_DIR`, `TUTTI_CA_SCRIPT` and `TUTTI_NETWORK_PORT=7443`. When it finishes it names `https://<name>.local:7443/` too. The CA is already trusted in the login keychain (L2-058), so the new names open without a warning on this Mac (AC1).

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-075`](../../../specs/L2.md#l2-075-certificate-for-the-macs-network-name) | [`L1-023`](../../../specs/L1.md#l1-023-client-access-from-the-home-network) | `https://<name>.local:7443` and `https://<address>:7443` on this Mac, over a certificate from the local CA that names `tutti.local`, `<name>.local` and the address, `serverAuth`, RSA 2048 with SHA-256, at most 825 days; a new one within 60 s of a change of name or address, and 30 days before it expires. |
| [`L2-058`](../../../specs/L2.md#l2-058-local-install-at-httpstuttilocal) | [`L1-013`](../../../specs/L1.md#l1-013-node-runtime-and-hosting) | `https://tutti.local` stays on 443, served the same certificate. |

## Diagrams

### System context

![System context — Certificate for the Mac's network name](diagrams/c4-context.png)

### Class structure

![Class structure — Certificate for the Mac's network name](diagrams/class.png)

### The owner renames the Mac

![The owner renames the Mac — Certificate for the Mac's network name](diagrams/sequence.png)

## Notes

- One certificate for every name keeps a single thing to renew and trust; `tutti.local.pem` stays for an install without the network listener.
- `tutti.local` is not answered on 7443: it means this Mac only, and stays on 443.
- A Mac with no private IPv4 address gets a certificate for its name alone; the address is added when it has one.
- The 60 s bound comes from the 15 s check plus the time to issue a certificate, about a second.
- Windows and Linux hosts are out of scope.
