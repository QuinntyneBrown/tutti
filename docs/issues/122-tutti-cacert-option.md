# 122 — The tutti certificate file option

**Status:** Completed · **Type:** Slice · **Journey:** J22 · **Effort:** 1 day

Epic: [118 — The tutti command](118-epic-tutti-command.md)

## Goal

`tutti --cacert <file>`, or `TUTTI_CA_CERT`, lets `tutti` trust Tutti's certificate authority on a computer that has not installed it, and says plainly when a certificate is not trusted.

## Requirements

Update these in [L2](../specs/L2.md) at definition of done step 1: set the **Status:** line, and adapt the wording where the design has moved on.

- [L2-082](../specs/L2.md#l2-082-tutti-certificate-option) — tutti certificate option (AC1-AC4)

## Design

- Detailed design, written at step 6: `docs/detailed-designs/cli/tutti-command/README.md` (certificates)

## Depends on

- [119 — tutti submit and tutti jobs](119-tutti-submit-and-jobs.md)

## Scope

- Trust built from the system's authorities plus the file's, in PEM or DER; the host name always checked; no option to skip the check.
- Tests with a test authority and a TLS test server.

## Out of scope

- Pinning a single certificate.

## Acceptance tests

Write each test first and watch it fail for the expected reason. Each test file starts with a `Traces to:` comment naming its requirements.

- **L2-082 AC1**: Given a Tutti whose certificate comes from an authority this computer does not trust, when `tutti jobs` runs without `--cacert`, then it exits 5 with the message above.
- **L2-082 AC2**: Given the same Tutti, when `tutti jobs --cacert tutti-ca.pem` runs, or `tutti jobs` with `TUTTI_CA_CERT` naming the authority in DER, then it succeeds.
- **L2-082 AC3**: Given `--cacert` names a different authority, then `tutti` exits 5; given a file that is not a certificate, then it exits 2 and names the file.
- **L2-082 AC4**: Given a certificate from the trusted authority but for another host name, then `tutti` exits 5.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-082 Implemented
- [x] 2. Journeys updated at start — J22 (now 75%)
- [x] 3. Magic Patterns design confirmed (UI) — N/A: terminal command, with no screens; its messages are specified in L2-082
- [x] 4. HTML mocks match the design (UI) — N/A: terminal command, with no screens; its messages are specified in L2-082
- [x] 5. Design system updated (UI) — N/A: terminal command, with no screens; its messages are specified in L2-082
- [x] 6. Detailed design written — [cli/tutti-command](../detailed-designs/cli/tutti-command/README.md), certificates
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `TuttiCertificateTests`
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- Planned on 2026-12-20 under the client programs epic.
- Completed on 2026-12-20. The certificate message of 119 now follows L2-082.
