# Trust the certificate on devices

## Overview

A phone or another computer trusts `https://<name>.local:7443` (L2-075) only once it trusts the certificate authority that signed it, Tutti's local CA. The Network section of Settings shows that authority (its name, file, expiry and SHA-256 fingerprint), downloads it, and gives the steps for each kind of device and command-line client. A device downloads it before it trusts Tutti, so the gateway serves it over plain HTTP. It goes to this computer and, while home network access is on (L2-076), to the home network. Every other plain-HTTP address still redirects to HTTPS, and the authority's private key is never served.

- **the authority** — `tls/ca.pem` in the data folder, made once by the installer (`installer/macos/local-ca.sh`, `CN=Tutti Local CA (<user>)`, beside `ca-key.pem`)
- **`tutti-ca.crt`** — the name devices see for the authority: DER at `http://<name>.local/tutti-ca.crt`, PEM at `/tutti-ca.pem`
- **the fingerprint** — SHA-256 of the DER, upper-case hex pairs joined by `:`, as browsers and `openssl x509 -fingerprint -sha256` show it

## Description

- **Gateway** (`scripts/lib/gateway.mjs`) — the port 80 listener keeps one job besides redirecting: serving the authority.
  - **Who connects.** Its `connection` filter now admits what port 7443 admits: this computer, and the home network while the switch is on. Other peers are destroyed before a byte is read.
  - **Checked on every request.** Each request on a kept-alive connection checks the peer again (`admits`) on ports 80 and 7443. So turning the switch off also ends a device's open connection at its next request.
  - **The authority.** `handleHttpRedirect` answers exactly `GET` or `HEAD` `/tutti-ca.crt` and `/tutti-ca.pem`. It reads `ca.pem` and parses it with `X509Certificate`, so a key in the file could never be sent. It answers with `application/x-x509-ca-cert` (DER) or `application/x-pem-file`, as an attachment, `no-store` and `nosniff`. With no authority it answers `404`.
  - **Everything else** is a `308` to HTTPS. For the network name and the Mac's address, the target is port 7443 (`https://quinns-mac.local:7443/…`), because a device can't open `tutti.local`. Other names still go to 443. No path reads any other file, so `ca-key.pem` cannot be reached.
- **Node** (`Settings/HomeNetwork.cs`, `Api/NetworkEndpoints.cs`)
  - `LocalAuthority` reads `tls/ca.pem` from the data folder: its common name, expiry, SHA-256 fingerprint and DER. It returns null if the file is missing or unreadable. It never opens `ca-key.pem`.
  - `GET /api/node/network` adds `certificate: { name, file, validUntil, fingerprint }`, left out with no authority.
  - `GET /api/node/network/certificate` downloads the DER as `tutti-ca.crt`, or `404`. Both routes are owner-only (`RequireOwner`): a client token gets `403`, and no session gets `401`.
- **Network section** (`settings/network-page`, `trust-guide/`)
  - **Certificate.** A description list shows Name ("Tutti Local CA (quinn) · quinns-mac.local"), File, Valid until ("19 December 2028", en-GB) and SHA-256, with a compact **Copy fingerprint**. Then **Download certificate** (a primary link to `/api/node/network/certificate`, `download="tutti-ca.crt"`) and the advice to check the fingerprint. With no authority, an info message says to run the installer, and the Trust part is left out.
  - **Trust the certificate.** `app-trust-guide` holds two tablists, **Device** and **Command-line client**, each over one panel labelled by its selected tab. They use the library `Tabs` with `idPrefix`: ← / → move and select, Home and End jump, and the bar scrolls sideways inside itself on a phone.
    - The device steps use the library `Steps` and give the download address, `http://<name>.local/tutti-ca.crt`. The authority is named as devices show it.
    - The iPhone steps end with full trust in Certificate Trust Settings, with the note that step 3 is easy to miss.
    - Computers covers Mac, Windows, Linux (commands to copy) and Firefox.
    - curl, Node and Python each show a `CodeBlock` with `copy` that trusts `tutti-ca.crt` (`--cacert`, `NODE_EXTRA_CA_CERTS`, `verify=`) and calls `/api/jobs` with `$TUTTI_TOKEN`.
    - While home network access is off, the device lead adds "Turn on Home network first, so the device can download the certificate."
- **Library** (`@tutti/components`)
  - `tutti-steps` with `li[tuttiStep]` is new: CSS-numbered, `role="list"`, each step's text in one span, and an optional note.
  - `tutti-code-block` gains `copy`: a compact Copy button named by it; the lines keep their breaks, scroll sideways and draw no ligatures.
  - `tutti-tabs` gains `idPrefix`.
  - The `download` icon is added.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-077`](../../../specs/L2.md#l2-077-trust-the-certificate-on-each-device) | [`L1-023`](../../../specs/L1.md#l1-023-client-access-from-the-home-network) | The Certificate part with its name, file, expiry and fingerprint, Copy fingerprint and Download certificate. The gateway serves the authority over plain HTTP to this computer and, while home network access is on, the home network, and redirects everything else. The device and command-line steps, with tabs that scroll on a phone and work with the arrow keys. |
| [`L2-076`](../../../specs/L2.md#l2-076-client-calls-from-the-home-network) | [`L1-023`](../../../specs/L1.md#l1-023-client-access-from-the-home-network) | The same peers as port 7443, checked for each request. |

## Diagrams

### System context

![System context — Trust the certificate on devices](diagrams/c4-context.png)

### Class structure

![Class structure — Trust the certificate on devices](diagrams/class.png)

### An iPhone trusts Tutti

![An iPhone trusts Tutti — Trust the certificate on devices](diagrams/sequence.png)

## Notes

- The authority goes over plain HTTP because nothing else is open to a device that doesn't trust Tutti yet. The fingerprint shown in the app, which the owner reads on this computer, is what makes that safe: the advice is to check it before trusting the file.
- Only `ca.pem` is ever read, and it is parsed as a certificate before it is sent. A wrong file, or a key pasted into it, gets a `404`, never its bytes.
- Magic Patterns calls the authority "Tutti local CA". The app uses its real common name, because that is what the device lists under its certificates, and the steps tell the owner to look for it.
- An iOS configuration profile (`.mobileconfig`) and a QR code are out of scope. A check on a real iPhone and a real Android phone (AC5) is the owner's to make; see [116](../../../issues/116-trust-certificate-on-devices.md).
