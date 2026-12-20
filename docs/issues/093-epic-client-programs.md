# 093 — Epic: Client programs run jobs on Tutti

**Status:** Completed · **Type:** Epic · **Journey:** n/a · **Effort:** 68.5 days

## Goal

Any client program can run jobs on Tutti's computers. A client is any outside program, a command-line tool or a web app on a tablet, phone or computer; Tutti knows none by name, only by the client token the owner gives it. A client signs in with its token, submits jobs through the existing jobs endpoint, follows them live or gets a signed callback, reads their output and cancels them, and sees only the jobs it sent. It reaches Tutti from this computer or the home network, at the Mac's network name, over a certificate its device trusts. Calls from the internet are refused.

Journeys served: J18, J19, J20, J21, J22, J23.

Requirements: L1-020 to L1-025 in [L1](../specs/L1.md), and L2-059 to L2-088 in [L2](../specs/L2.md).

## Epics

6 epics and 30 slices, 68.5 days in all. Each slice is a thin, testable increment of no more than 4 days that follows the [definition of done](../definition-of-done.md), and lists the acceptance tests for its own requirements. Work the epics in this order; each builds only on finished epics.

| Order | Epic | Slices | Effort (days) | Starts when |
| --- | --- | --- | --- | --- |
| 1 | [094 — Client tokens](094-epic-client-tokens.md) | 095–099 | 13.5 | now: it builds on completed epics only |
| 2 | [100 — Client jobs API](100-epic-client-jobs-api.md) | 101–106 | 13 | 094 is Completed |
| 3 | [107 — Live updates for clients](107-epic-live-updates.md) | 108–112 | 13 | 094 and 100 are Completed |
| 3 | [113 — Client programs on the home network](113-epic-home-network.md) | 114–117 | 12 | 094 and 100 are Completed |
| 3 | [118 — The tutti command](118-epic-tutti-command.md) | 119–123 | 8 | 094 and 100 are Completed |
| 4 | [124 — Client API docs and examples](124-epic-client-api-docs.md) | 125–129 | 9 | 107, 113 and 118 are Completed |

Epics 107, 113 and 118 run in parallel once 094 and 100 are done, and no slice in one of them depends on another of them: [123 — tutti follow](123-tutti-follow.md) reads the output stream the job's page already uses, not the new event stream of 107. Epic 124 starts when all three are done.

Tick an epic when all its slices are Completed.

- [x] [094 — Epic: Client tokens](094-epic-client-tokens.md) — 13.5 days
- [x] [100 — Epic: Client jobs API](100-epic-client-jobs-api.md) — 13 days
- [x] [107 — Epic: Live updates for clients](107-epic-live-updates.md) — 13 days
- [x] [113 — Epic: Client programs on the home network](113-epic-home-network.md) — 12 days
- [x] [118 — Epic: The tutti command](118-epic-tutti-command.md) — 8 days
- [x] [124 — Epic: Client API docs and examples](124-epic-client-api-docs.md) — 9 days

## What clients need, and where

Each need in the request, the requirement that specifies it, and the slice that ships it with its acceptance tests.

| Need | Requirement | Slice |
| --- | --- | --- |
| Any client program can run jobs on Tutti's computers | L1-020 to L1-025 | this epic |
| A client is any outside program; Tutti knows none by name | L2-059, L2-060 AC5 | 095, 096 |
| Clients are command-line tools or web apps | L2-079, L2-078, L2-088 | 119, 117, 129 |
| Web-app clients run on a tablet, phone or computer | L2-076, L2-077, L2-088 | 115, 116, 129 |
| Command-line clients send the token in a header | L2-060 AC1 | 096 |
| Command-line clients read the token from an environment variable | L2-079 AC2, AC7 | 119 |
| A tutti command submits, follows and cancels jobs | L2-079, L2-083, L2-081 | 119, 123, 121 |
| The command can wait for a job, then print its output | L2-080 | 120 |
| The command accepts a certificate file option | L2-082 | 122 |
| Trusting the certificate is documented in curl, Node and Python | L2-077 AC4, L2-085 AC3, L2-086, L2-087 | 116, 126, 127, 128 |
| A client signs in with a token | L2-060 | 096 |
| The owner creates, names and revokes client tokens in Settings | L2-059, L2-061 (under Clients & network) | 095, 097 |
| Clients submit jobs through Tutti's existing jobs endpoint | L2-062 AC1 | 098 |
| A job carries a prompt, an output format and a time limit | L2-065, L2-064 | 102, 101 |
| A job can ask for JSON output matching a given schema | L2-066 AC1, AC3-AC5 | 103 |
| Tutti checks the output against that schema before finishing | L2-066 AC2 | 103 |
| A client can give a callback address for each job's result | L2-073 | 111 |
| Tutti calls back when a job finishes, fails or is cancelled | L2-073 AC1, AC2; L2-074 | 111, 112 |
| Callbacks are signed, so clients can trust where they came from | L2-073 AC1, AC3, AC5 | 111 |
| A client can follow a job's live event stream | L2-070, L2-071 | 108, 109 |
| Web apps follow jobs with Server-Sent Events, not WebSockets | L2-070 AC3, AC5; L2-088 AC1 | 108, 129 |
| Streams accept the token in the address | L2-070 AC2, AC8 | 108 |
| Streams resume after a dropped connection, missing no events | L2-072 | 110 |
| A client can find its jobs again after a reload | L2-062 AC2, L2-079 AC6, L2-088 AC2 | 098, 119, 129 |
| A client can read a job's output | L2-065 | 102 |
| A client can cancel its jobs | L2-067 | 104 |
| A client sees and changes only the jobs it sent | L2-062 AC2-AC6, L2-067 AC2 | 098, 104 |
| Each job records which client sent it | L2-062 AC1 | 098 |
| The Jobs page shows each job's client | L2-063 AC1, AC4; and on the job's page, AC2 | 099 |
| Sending the same job twice, with one key, makes one job | L2-068 | 105 |
| Say plainly when no computer can take a job | L2-069 (API AC1-AC6, the job's page AC7) | 106 |
| Accept client calls from the home network, with a token | L2-076 AC1, AC3, AC7 | 115 |
| Refuse the internet; only this computer and home Wi-Fi | L2-076 AC2, AC4, AC5; L2-073 AC4 | 115, 111 |
| Answer at the Mac's network name, such as mac-name.local | L2-075 AC1, AC3 | 114 |
| Serve a certificate for that name that devices can trust | L2-075 AC2, AC5; L2-077 AC5 | 114, 116 |
| Show the owner how to trust it on Android, iOS and computers | L2-077 | 116 |
| Allow each web app's origin (CORS), set per client token | L2-078 | 117 |
| Document the client API, with examples | L2-084 to L2-088 | 125 to 129 |
| Acceptance tests for every item; each issue lists its own | every slice's Acceptance tests section | all slices |

## Designs

The designs are complete in Magic Patterns, as screens of the [Tutti App](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=jZ2Uged67cfRi82E3uhKt7) design in the Tutti Peer Network Branding file. Each UI slice links the screens and states it builds, and confirms them at step 3. The specs decide behaviour and the designs decide look and layout.

- [Clients](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=b9zwiSeG5f6dyREKToSKBy): the Settings page's Clients section, the New client and token dialogs, the client drawer with its web origins, and revoking. Slices 095, 097 and 117.
- [Settings Network](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=qYW9eiR8ZHu4Qpq2VDmAL5): the address, the Home network switch, the certificate and the steps to trust it on each device and in curl, Node and Python. Slices 115 and 116.
- [Job Detail](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=sRXcE1dL4XW8zx9mDjcG9V): the job's own page, with Sent by, the key, why no computer can take it, the callback and its attempts, and the output schema. Slices 099, 103, 105, 106, 111 and 112.
- [Factory](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=nYebts8Y4KGQHa4cuTVSVK): the **Clients & network** button, each row's sender and follow-up notes, and the **Sent by** filter. Slices 095, 099, 103 to 106, 111 and 112.

Intentional differences, which the mocks follow:

- The design's sample tokens start `tt_`; the specs keep `tutti_`, which is easier to spot when one leaks and is what the redaction rule matches.
- The design's curl, Node and Python samples call `/v1/jobs`; the specs keep the existing `/api/jobs`, as the request asked.
- The design's sample schema mismatch is a Succeeded job; the specs fail it, keeping the output marked as not matching ([103](103-json-output-schema.md)).
- The Job Detail screen has no live output, result or dependencies yet; [099](099-jobs-page-shows-client.md) adds them to it from the drawer at step 3, since the page replaces the drawer.
- The design shows home network access on; the specs start it off until the owner turns it on ([115](115-home-network-access.md)).

## Decisions

Choices made while planning. Each slice's step 1 can revisit them.

- **Tokens.** `tutti_` and 43 random base64url characters, sent as `Authorization: Bearer`. Each computer keeps only SHA-256 hashes of its own tokens, and never sends them to peers. A client talks to the computer whose owner gave it the token; its jobs run anywhere in the factory.
- **What a token reaches.** An allowlist: `GET /api/client`, `POST /api/jobs`, `GET /api/jobs`, `GET /api/jobs/{id}`, `GET /api/jobs/{id}/events` (history and stream), `GET /api/jobs/{id}/output` (the existing output stream, for `tutti follow`) and `POST /api/jobs/{id}/cancel`, all limited to the client's own jobs. Other jobs answer `404`; every other route, retry included, answers `403`.
- **Streams.** Server-Sent Events on `GET /api/jobs/{id}/events` with `Accept: text/event-stream`; the token can go in the address (`?access_token=`) on streams only. Event IDs cover both status changes and output lines, so `Last-Event-ID` resumes without gaps.
- **Callbacks.** HMAC-SHA256 under a secret that the client sends with the job. The secret stays on the computer that took the job; the URL, state and attempts are in the ledger, so every computer shows them. 5 tries, 30 s, 1 min, 2 min and 4 min apart, then the owner can send it once more. Callback addresses follow the inbound rule: this computer or the home network, never the internet.
- **One key, one job.** `Idempotency-Key` per client, kept 24 h whatever the job's status. The existing `dedupKey` only matches active jobs.
- **Home network.** Through the gateway on port 7443 at `<name>.local` and the Mac's address, as the design shows; `tutti.local` stays on 443 and the node stays on loopback. Off until the owner turns on the **Home network** switch. The UI and owner routes stay on this computer. The certificate comes from the local authority that [088](088-local-install-tutti-local.md) set up. macOS first; Windows and Linux hosts are later work.
- **Client kind.** A token with at least one allowed web origin is a web app, and one without is a command-line client. The job records the kind with the client's name, for the icons and the **Sent by** fact.
- **`tutti`.** It takes the token only from `TUTTI_TOKEN`, never as an argument, and has no option to skip certificate checks.

## Done when

Every epic above is Completed, J18 to J23 are at 100 % in [journeys.md](../journeys.md), and L2-059 to L2-088 are Implemented.
