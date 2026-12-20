# 115 — Accept client calls from the home network, and refuse the internet

**Status:** Completed · **Type:** Slice · **Journey:** J21 · **Effort:** 4 days

Epic: [113 — Client programs on the home network](113-epic-home-network.md)

## Goal

In the Network section of Settings, the owner sees the address client programs use and turns on home network access. A phone, tablet or computer on the home Wi-Fi then calls Tutti at `https://<mac-name>.local:7443` with a token. Everything else from other devices is refused, and nothing from the internet gets through.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-076](../specs/L2.md#l2-076-client-calls-from-the-home-network) — Client calls from the home network (AC1-AC8)
- [L2-042](../specs/L2.md#l2-042-local-web-host) — Local web host: the node still listens only on loopback; AC1 does not change
- [L2-047](../specs/L2.md#l2-047-local-api-protection) — Local API protection: the node trusts the gateway's home network mark, and never accepts a UI session from the home network

## Design

- Detailed design, written at step 6: `docs/detailed-designs/home-network/lan-access/README.md`
- Magic Patterns: the [Settings Network](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qYW9eiR8ZHu4Qpq2VDmAL5) screen's Address and Who can connect parts (states `default`, `loading`, `empty`, `error`, `busy`, `saved`; home network on and off).

## Depends on

- [114 — A certificate for the Mac's network name](114-certificate-for-network-name.md)
- [095 — Create and name client tokens in Settings](095-create-client-tokens.md)
- [096 — Sign in with a client token](096-sign-in-with-a-client-token.md)
- [098 — Clients submit jobs and see only their own](098-clients-submit-and-see-own-jobs.md)

## Scope

- The Network section: **Address** with **Copy address** and the IP fallback; **Who can connect** with the **Home network** switch and **Internet**, "Always refused"; its loading, "No address yet" and error states.
- `GET` and `PUT /api/node/network` as owner routes; the switch is off until the owner turns it on, and the gateway follows it within 1 s.
- The gateway's peer filter on port 7443: this computer, plus the active interface's subnet while the switch is on; nothing else, closed before TLS.
- From other devices: client routes with a token only, marked by the gateway as from the home network (replacing any mark the request brought).
- The node: no UI session and no owner route from the home network.
- Gateway tests with fake peer addresses (public, another subnet, the same subnet); a manual check from a phone, recorded in the Notes.

## Out of scope

- CORS: [117](117-cors-per-client-token.md). The Certificate and Trust the certificate parts: [116](116-trust-certificate-on-devices.md).

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-076 AC1**: Given home network access is on and a phone on the same Wi-Fi trusts the certificate, when it calls `https://quinns-mac.local:7443/api/client` with a valid token, then the response is `200` with the client's name; when it then posts a job and reads it, then it gets `202` and its job.
- **L2-076 AC2**: Given home network access is off, which it is until the owner turns it on, when the phone connects to port 7443, then the gateway closes the connection before the TLS handshake, and the Network section reads "Only programs on this computer can send jobs. Other devices are refused."
- **L2-076 AC3**: Given a device on the Wi-Fi, when it calls `https://quinns-mac.local:7443/api/jobs` without a token, or opens `https://quinns-mac.local:7443/`, then the response is `401` or `403`, and no session cookie is set.
- **L2-076 AC4**: Given a connection from a public address, such as one forwarded by the router, when it reaches port 7443 with home network access on, then the gateway closes it before the TLS handshake.
- **L2-076 AC5**: Given a device on the Wi-Fi, when it connects to port 7700 or port 443 on the Mac's address, then the connection is refused or closed.
- **L2-076 AC6**: Given a request from the home network that claims to come from this computer, when it arrives, then the gateway replaces the claim, and the node treats the request as coming from the home network.
- **L2-076 AC7**: Given the owner opens the Network section, then it shows the address with **Copy address** and the fallback line with the Mac's IP address; when the owner turns the switch on, then it reads "Turning on…", then "Saved. Home-network access is on."; given the Mac has no network, then the address reads "No address yet".
- **L2-076 AC8**: Given a viewport under 576 px, when the Network section is shown in either theme, then nothing scrolls sideways, and axe reports no serious or critical violations.
- Regression: L2-042 AC1, a connection to port 7700 from another computer is refused; L2-058 AC2 for `tutti.local`.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-076 Implemented, with how the switch, the mark and the Wi-Fi name work; L2-042 and L2-047 note the gateway's port 7443 and the home network mark
- [x] 2. Journeys updated at start — J21 stays 14 days; 46% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — designed in [Settings Network](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qYW9eiR8ZHu4Qpq2VDmAL5); its Address and Who can connect parts and their states cover AC2 and AC7
- [x] 4. HTML mocks match the design (UI) — `pages/settings-network` in seven states; differences in the mocks' README, note 9
- [x] 5. Design system updated (UI) — new Settings section, Address field and Access list pages; Copy button's `name`; each in `@tutti/components` with the house, globe and lock icons
- [x] 6. Detailed design written — [home-network/lan-access](../detailed-designs/home-network/lan-access/README.md); `docs/hosting-macos.md` lists `TUTTI_NETWORK_STATE`
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `tests/home-network.test.mjs` (the gateway with fake peers: public, another subnet, the same subnet, IPv6), `HomeNetworkTests` (the owner routes and the mark), the Network page's spec, and axe, keyboard and 320 px checks in Playwright
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The macOS firewall may ask once to allow incoming connections for the gateway; the design says how the installer handles it.
- The switch starts off, so a new install accepts nothing from other devices until the owner chooses to. The design's demo shows it on.
- Decisions made while building it:
  - The switch is a file in the node's data folder, which the gateway reads for every connection: no second API between them, and a change applies to the next connection.
  - The gateway checks the token's presence, the node checks the token: a device without one never reaches the node, and one with a bad token gets the node's `401` and counts against that device alone.
  - Under the firewall the installer only explains: allowing node needs `sudo`, which it never runs.
- Manual check from a phone: not yet made. It needs the certificate trusted on the phone, which [116](116-trust-certificate-on-devices.md) shows how to do. On this Mac, `https://<name>.local:7443/api/ping` answers `200` over the trusted certificate.
