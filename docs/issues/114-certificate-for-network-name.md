# 114 — A certificate for the Mac's network name

**Status:** Open · **Type:** Slice · **Journey:** J21 · **Effort:** 2.5 days

Epic: [113 — Client programs on the home network](113-epic-home-network.md)

## Goal

On this Mac, `https://<mac-name>.local:7443` and `https://<address>:7443` open Tutti over a certificate that names them. The certificate is renewed before it expires and issued again when the name or the address changes.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-075](../specs/L2.md#l2-075-certificate-for-the-macs-network-name) — Certificate for the Mac's network name (AC1-AC5)
- [L2-058](../specs/L2.md#l2-058-local-install-at-httpstuttilocal) — Local install at https://tutti.local: the gateway also answers the network name

## Design

- Detailed design, written at step 6: `docs/detailed-designs/home-network/network-certificate/README.md`

## Depends on

- [088 — Install Tutti on this Mac at https://tutti.local, versioned and redeployed on each completed issue](088-local-install-tutti-local.md)

## Scope

- `installer/macos/local-ca.sh`: one server certificate that names `tutti.local`, `<name>.local` and the Mac's home network address.
- A second gateway listener on port 7443 (configurable) for `<name>.local` and the address, including from this Mac's own network addresses; it loads a new certificate without a restart. `tutti.local` stays on 443.
- Watching the local host name (`scutil`) and the address, and issuing a new certificate within 60 s of a change; renewing 30 days before expiry.
- Script tests with shimmed `scutil` and `openssl`, like `tests/gateway.test.mjs` and `tests/service-macos.test.mjs`.

## Out of scope

- Calls from other devices: [115](115-home-network-access.md).
- Windows and Linux hosts.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-075 AC1**: Given the installer has run on a Mac named `quinns-mac`, when `curl https://quinns-mac.local:7443/api/ping` runs on that Mac without `-k`, then it succeeds.
- **L2-075 AC2**: Given the served certificate, when it is inspected, then its `subjectAltName` lists `tutti.local`, `quinns-mac.local` and the Mac's address (such as `192.168.1.24`), its extended key usage is `serverAuth`, and it is valid for at most 825 days.
- **L2-075 AC3**: Given the owner changes the Mac's local host name to `studio-mac`, when 60 s pass, then `https://studio-mac.local:7443` is served with a certificate that names it.
- **L2-075 AC4**: Given the router gives the Mac the new address `192.168.1.31`, when 60 s pass, then `https://192.168.1.31:7443` is served with a certificate that names it.
- **L2-075 AC5**: Given the certificate expires in 29 days, when the gateway starts, then it issues a new one.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [ ] 1. L1/L2 requirements added or updated
- [ ] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI) — N/A: no screen changes; the installer and gateway change
- [x] 4. HTML mocks match the design (UI) — N/A: no screen changes; the installer and gateway change
- [x] 5. Design system updated (UI) — N/A: no screen changes; the installer and gateway change
- [ ] 6. Detailed design written
- [ ] 7. Acceptance tests written and failing, then passing; `npm test` green
- [ ] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The design gives the address with port 7443 and an IP fallback for devices that cannot resolve `.local` names, so the certificate names the address too.
