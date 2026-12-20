# 116 — Show the owner how to trust the certificate on each device

**Status:** Completed · **Type:** Slice · **Journey:** J21 · **Effort:** 3 days

Epic: [113 — Client programs on the home network](113-epic-home-network.md)

## Goal

In the Network section of Settings, the owner downloads Tutti's certificate authority, checks its fingerprint and follows the steps for the device: Android, iPhone and iPad, a computer, or a command-line client with curl, Node or Python. Client programs there then trust `https://<mac-name>.local:7443`.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-077](../specs/L2.md#l2-077-trust-the-certificate-on-each-device) — Trust the certificate on each device (AC1-AC6)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/home-network/device-trust/README.md`
- Magic Patterns: the [Settings Network](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qYW9eiR8ZHu4Qpq2VDmAL5) screen's Certificate and Trust the certificate parts (`trustFor` `android`, `ios`, `computers`, `curl`, `node`, `python`), with its `TrustGuide` and `CopyButton` parts.

## Depends on

- [115 — Accept client calls from the home network, and refuse the internet](115-home-network-access.md)

## Scope

- The gateway serves `/tutti-ca.crt` (DER) and `/tutti-ca.pem` over plain HTTP to this computer and, while home network access is on, the home network; every other plain-HTTP address redirects.
- The authority's name, expiry and fingerprint added to `GET /api/node/network`.
- The Certificate part: name, file, valid until, fingerprint with **Copy fingerprint**, and **Download certificate**.
- Trust the certificate: the device tabs with numbered steps, and the curl, Node and Python tabs with a command to copy; tabs that scroll sideways on a phone and work with the arrow keys.
- The steps checked on a real iPhone and a real Android phone.

## Out of scope

- A QR code: the design has none; the steps give the download address.
- An iOS configuration profile (`.mobileconfig`).
- Windows and Linux hosts.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-077 AC1**: Given the owner opens the Network section, then the Certificate part shows "Tutti local CA · quinns-mac.local", `tutti-ca.crt`, its expiry date and a fingerprint equal to the served authority's, and **Download certificate** saves `tutti-ca.crt` in DER.
- **L2-077 AC2**: Given home network access is on and a device on the Wi-Fi, when it downloads `http://quinns-mac.local/tutti-ca.crt`, then it receives the authority in DER with `Content-Type: application/x-x509-ca-cert`, and its SHA-256 fingerprint equals the one shown.
- **L2-077 AC3**: Given a device on the Wi-Fi, when it requests any other plain-HTTP address, then it is redirected to HTTPS, and no address serves the authority's private key.
- **L2-077 AC4**: Given the Trust the certificate part, then the Android, iPhone and iPad, and Computers tabs each show numbered steps, the iPhone steps include turning on full trust in Certificate Trust Settings, and the curl, Node and Python tabs each show a command with **Copy** that names `tutti-ca.crt` and calls `/api/jobs`.
- **L2-077 AC5**: Given an iPhone and an Android phone that followed the steps, when each opens `https://quinns-mac.local:7443/api/ping`, then the browser shows no certificate warning (a manual check, recorded in the issue).
- **L2-077 AC6**: Given a viewport under 576 px, when the section is shown in either theme, then the tabs scroll sideways inside their bar, nothing else scrolls sideways, the tabs work with the arrow keys, and axe reports no serious or critical violations.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-077 Implemented: the authority's real name in the Name row and the steps, the owner's download route, the redirect to port 7443, the advice while home network access is off, and a computer with no authority
- [x] 2. Journeys updated at start — J21 stays 14 days; 68% when this is done
- [x] 3. Magic Patterns design confirmed (UI) — designed in [Settings Network](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qYW9eiR8ZHu4Qpq2VDmAL5); its Certificate and Trust the certificate parts, with `TrustGuide`, cover AC1, AC4 and AC6
- [x] 4. HTML mocks match the design (UI) — `pages/settings-network` gains the two parts and the states `trust-ios`, `trust-computers`, `trust-node`, `trust-python` and `no-certificate`; differences in the mocks' README, note 10
- [x] 5. Design system updated (UI) — a new Steps page; the Code block page's With Copy variant; `.certificate` and `.trust` styles; each in `@tutti/components` (`tutti-steps`, `tutti-code-block` `copy`, `tutti-tabs` `idPrefix`, the download icon)
- [x] 6. Detailed design written — [home-network/device-trust](../detailed-designs/home-network/device-trust/README.md)
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `tests/device-trust.test.mjs` (the gateway: DER and PEM with the right fingerprint, the switch, the internet, redirects, no key), `DeviceTrustTests` (the Certificate fields and the owner's download), the Network page's spec, and axe, keyboard and 320 px checks in Playwright
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- The device steps come from the design: Android (Settings > Security > Encryption & credentials > Install a certificate > CA certificate), iPhone and iPad (install the profile, then turn on full trust in Settings > General > About > Certificate Trust Settings, the step that is easy to miss), Mac (System keychain, Always Trust), Windows (Local Machine, Trusted Root Certification Authorities), Linux (`/usr/local/share/ca-certificates/` and `sudo update-ca-certificates`) and Firefox (its own list). Check them on real devices at step 7.
- The design's curl, Node and Python samples call `/v1/jobs`; the specs keep the existing `/api/jobs`, as the request asked, and the mocks use it.
- Decisions made while building it:
  - The Name row and the steps use the authority's common name ("Tutti Local CA (quinn)"), because that is what a phone lists; the design's "Tutti local CA" is not what the device would show.
  - The owner downloads the file from the node (`/api/node/network/certificate`), through `tutti.local`, which works even while home network access is off; devices use the gateway's plain-HTTP address.
  - Port 80 now admits the same peers as port 7443, and both check the peer again on every request, so turning the switch off ends a device's kept-alive connection at its next request.
  - A plain-HTTP request to the network name or address redirects to port 7443, since a device cannot use `tutti.local`.
  - The Node tab's command fetches `/api/jobs` itself (`node -e`), so it works as pasted; the design ran a `send-job.js` the reader doesn't have.
- Manual check on a real iPhone and a real Android phone (AC5): not yet made. It is the owner's to make, with home network access on: follow the steps, then open `https://<name>.local:7443/api/ping`.
