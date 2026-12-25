# Tutti client API

Your own programs can send agent jobs to Tutti and follow them: a script, a command-line tool, a service on the home network, or a web app on a phone. This page is the whole client API. [`openapi.yaml`](openapi.yaml) describes the same routes as OpenAPI 3.1, and a test sends its requests to Tutti and checks every answer against it.

If you only need a terminal, use [the `tutti` command](#the-tutti-command): it does all of this for you.

## Contents

- [Get a token](#get-a-token)
- [Addresses](#addresses)
- [Sign in](#sign-in)
- [Routes](#routes)
- [The job draft](#the-job-draft)
- [Statuses and waiting](#statuses-and-waiting)
- [Output](#output)
- [Event streams](#event-streams)
- [Callbacks](#callbacks)
- [Web apps and CORS](#web-apps-and-cors)
- [Certificates](#certificates)
- [Errors](#errors)
- [Limits](#limits)
- [Examples](#examples)
- [The tutti command](#the-tutti-command)

## Get a token

A client is any program that holds a client token. The owner of the computer makes one for each program:

1. In Tutti, select **Clients & network** in the header.
2. Under **Clients**, select **New client**, name it after the program (for example "Invoice bot"), and select **Create token**.
3. Copy the token. Tutti shows it once and keeps only a hash of it.

A token is `tutti_` followed by 43 characters. Keep it out of your code and your shell history: put it in an environment variable such as `TUTTI_TOKEN`, or in your platform's secret store. The owner can rename or revoke a token at any time; a revoked token stops working at once, and the jobs it sent keep running.

A token belongs to the computer that made it. Each client sees and controls only the jobs it sent.

## Addresses

| From | Address |
| --- | --- |
| The computer that runs Tutti | `https://tutti.local` |
| Another device on the home network | `https://<name>.local:7443` |

`<name>` is the computer's network name, shown under **Clients & network**, then **Network**, with **Copy address**. If a device can't find `<name>.local`, use the computer's address instead, such as `https://192.168.1.20:7443`; it can change when the router restarts.

Other devices can connect only while the owner has turned on **Home network** under **Who can connect**. Tutti always refuses the internet.

## Sign in

Send the token on every request:

```http
Authorization: Bearer tutti_…
```

No cookie or other header is needed. Check a token with [`GET /api/client`](#get-apiclient). A missing, unknown or revoked token gets `401`. After 10 failed sign-ins from one address within 60 s, that address gets `429` for 60 s, with `Retry-After`.

A token reaches only the routes below. Every other route of Tutti answers a token with `403`.

## Routes

The examples use curl with Tutti's certificate authority in `tutti-ca.pem` (see [Certificates](#certificates)) and the token in `TUTTI_TOKEN`:

```sh
export TUTTI_URL=https://tutti.local
alias tc='curl --fail-with-body -sS --cacert tutti-ca.pem -H "Authorization: Bearer $TUTTI_TOKEN"'
```

### `GET /api/client`

Who the token signs in as.

```sh
tc "$TUTTI_URL/api/client"
```

```json
{ "id": "6f1c2a8e-4b7d-4f3e-9a51-2d8c7e0b4f19", "name": "Invoice bot" }
```

### `POST /api/jobs`

Sends a job. The body is a [job draft](#the-job-draft). Tutti answers `202` as soon as it has recorded the job, with its ID and its address in `Location`; a computer that can run it takes it from the queue.

```sh
tc "$TUTTI_URL/api/jobs" -H 'Content-Type: application/json' -H 'Idempotency-Key: invoices-2026-12' \
  -d '{ "kind": "custom", "title": "Count the invoices", "prompt": "Count the invoices in invoices/ and give the total as JSON.",
        "output": { "format": "json", "schema": { "type": "object", "required": ["total"], "properties": { "total": { "type": "integer" } } } } }'
```

```json
{ "jobId": "3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637", "status": "Queued", "deduplicated": false }
```

When no computer can take the job yet, the answer says why in [`waiting`](#statuses-and-waiting).

**Retry safely with `Idempotency-Key`.** A network can drop the answer after Tutti has made the job. Send a key of your own, 1 to 128 characters from `A-Z`, `a-z`, `0-9` and `. _ : -`, and send the same request again if you get no answer: the same key and body within 24 hours give the first answer again, with `"deduplicated": true` and the header `Idempotency-Replayed: true`, and no second job. The same key with a different body is `422` with the code `idempotency-key-reused`. Keys of different clients never clash.

### `GET /api/jobs`

Your jobs, newest first; finished jobs by when they ended.

```sh
tc "$TUTTI_URL/api/jobs?status=active&limit=20"
```

```json
{
  "items": [
    { "jobId": "3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637", "kind": "custom", "title": "Count the invoices", "priority": "normal",
      "status": "Running", "attemptCount": 1, "maxAttempts": 3, "cancelRequested": false,
      "createdAt": "2026-12-20T18:02:58.29+00:00", "startedAt": "2026-12-20T18:02:59.01+00:00", "dependsOn": [],
      "client": { "id": "6f1c2a8e-4b7d-4f3e-9a51-2d8c7e0b4f19", "name": "Invoice bot", "kind": "cli" } }
  ],
  "total": 1
}
```

| Query | Meaning |
| --- | --- |
| `status` | `active` (Blocked, Queued, Running), `done` (Succeeded, Failed, Cancelled), or one status in lower case |
| `kind` | One [kind](#the-job-draft) |
| `q` | Words in the title |
| `within` | Only jobs that ended in the last this many minutes, 1 to 525600 |
| `place` | `others` for jobs another computer took, or `local-only` for jobs sent with `localOnly: true` |
| `limit` | 1 to 200; 50 if left out |
| `cursor` | The `nextCursor` of the page before. The last page has none. |

### `GET /api/jobs/{id}`

One job: its draft, status, the computer that holds it (`nodeName`), and once it has ended, `result` with the [output](#output).

```sh
tc "$TUTTI_URL/api/jobs/3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637"
```

```json
{
  "jobId": "3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637",
  "draft": { "kind": "custom", "title": "Count the invoices", "prompt": "Count the invoices in invoices/ and give the total as JSON.",
             "requiredCapabilities": [], "priority": "normal", "dependsOn": [], "maxAttempts": 3, "pushBranch": false,
             "output": { "format": "json", "schema": { "type": "object", "required": ["total"], "properties": { "total": { "type": "integer" } } } } },
  "status": "Succeeded",
  "client": { "id": "6f1c2a8e-4b7d-4f3e-9a51-2d8c7e0b4f19", "name": "Invoice bot", "kind": "cli" },
  "nodeName": "Kofi's ThinkPad",
  "attemptCount": 1,
  "cancelRequested": false,
  "idempotencyKey": "invoices-2026-12",
  "createdAt": "2026-12-20T18:02:58.29+00:00",
  "startedAt": "2026-12-20T18:02:59.01+00:00",
  "completedAt": "2026-12-20T18:03:41.77+00:00",
  "result": { "summary": "Read 3 invoices\nWrote the total", "exitCode": 0, "output": { "total": 3 } }
}
```

A job another client sent, or the owner sent from the Tutti app, is `404`, as if it did not exist. [`openapi.yaml`](openapi.yaml) lists every field.

### `POST /api/jobs/{id}/cancel`

Cancels a job you sent. A Blocked or Queued job is Cancelled at once; a Running job once the computer running it has stopped its agent, usually within seconds. The job then records your client as the one that cancelled it.

```sh
tc -X POST "$TUTTI_URL/api/jobs/3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637/cancel"
```

```json
{ "jobId": "3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637", "status": "Running", "cancelRequested": true }
```

A job that has already ended is `409`, "The job has already finished".

### `GET /api/jobs/{id}/events`

The job's live status and output as Server-Sent Events, with `Accept: text/event-stream`; see [Event streams](#event-streams). Without that header, the job's history as a JSON list of events, oldest first.

```sh
tc -N -H 'Accept: text/event-stream' "$TUTTI_URL/api/jobs/3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637/events"
```

```text
retry: 2000

id: 117819950910013444-0-0
event: status
data: {"jobId":"3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637","status":"Running","computer":"Kofi's ThinkPad","attempt":1}

id: 117819950910013444-1-0
event: output
data: {"line":"Read 3 invoices","at":"2026-12-20T18:03:12.40+00:00"}

id: 117819950910013447-1-0
event: status
data: {"jobId":"3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637","status":"Succeeded","computer":"Kofi's ThinkPad","attempt":1,"result":{"summary":"Read 3 invoices","exitCode":0,"output":{"total":3}}}

id: 117819950910013447-1-0
event: end
data: {}
```

### `GET /api/jobs/{id}/output`

The lines the agent prints. With `Accept: text/event-stream`, a stream: `snapshot` with every line so far, `output` with each batch of new lines, then `end`. Without that header, the lines so far as plain text.

```sh
tc "$TUTTI_URL/api/jobs/3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637/output"
```

```text
Read 3 invoices
Wrote the total
```

### `GET /api/jobs/{id}/artifacts`

List a job's files with the token that sent the job. The response is an empty array or a single group with `jobId`, `title` and `files`. Each file has an `id`, a suggested `name`, a `size` in bytes and a lowercase hex `sha256` digest. The list is available even when the computer that produced the files is offline.

```sh
tc "$TUTTI_URL/api/jobs/$JOB_ID/artifacts"
```

An agent publishes files by putting them directly in `TUTTI_ARTIFACTS_DIR`. A failed job can have a report. A successful job without published files can still offer `result.json` if the saved output is a complete JSON object or array. Use this route to include those files from older jobs. Log lines do not qualify. The ordinary job result, history, status stream and callbacks omit the file list.

### `GET /api/jobs/{id}/artifacts/{artifactId}`

Use an ID from the list. A successful response is an `application/octet-stream` attachment. Choose a local destination. Keep your token in the authorization header. The owner can also download the same files from the workflow run in Tutti.

```sh
curl --fail --show-error --silent --cacert tutti-ca.pem \
  -H "Authorization: Bearer $TUTTI_TOKEN" \
  "$TUTTI_URL/api/jobs/$JOB_ID/artifacts/$ARTIFACT_ID" --output invoice.csv
```

### `GET /api/client/workflows`

The saved workflows this token may start, with their parameters. The owner chooses them in Tutti, under **Clients & network**; a new token has none. `required` is false when the owner saved a value for the parameter.

```sh
tc "$TUTTI_URL/api/client/workflows"
```

```json
[{ "id": "5a0c7d14-2b9e-4c33-8f61-0d7be2a94c58", "title": "Create a client gallery",
   "parameters": [{ "name": "client", "required": true }, { "name": "2.style", "required": false }] }]
```

### `POST /api/client/workflows/{id}/runs`

Starts one of them. Give a text for each parameter; a step's own parameter is `<step>.<name>`. A wrong or missing one is `400` and starts nothing.

```sh
tc "$TUTTI_URL/api/client/workflows/5a0c7d14-2b9e-4c33-8f61-0d7be2a94c58/runs" \
  -H 'Content-Type: application/json' -H 'Idempotency-Key: gallery-harbour-studio' \
  -d '{ "parameters": { "client": "Harbour Studio" } }'
```

```json
{ "runId": "b7e2f9a0-61c4-4d0b-a8f5-3c9d1e57ab26", "workflowId": "5a0c7d14-2b9e-4c33-8f61-0d7be2a94c58", "status": "Running", "deduplicated": false }
```

The same `Idempotency-Key` and body give the same run for as long as Tutti keeps that run. Another workflow or body with that key is `422`. Add `callback` to be [called when the run ends](#callbacks).

### `GET /api/client/runs/{id}`

A run that this client started: its status and each step's. It holds no prompts, results or repositories. `finished` is true when nothing is left to run.

```json
{ "id": "b7e2f9a0-61c4-4d0b-a8f5-3c9d1e57ab26", "workflowId": "5a0c7d14-2b9e-4c33-8f61-0d7be2a94c58",
  "title": "Create a client gallery", "status": "Paused", "finished": false, "createdAt": "2026-12-20T18:03:12.40+00:00",
  "steps": [{ "step": 1, "title": "Prepare the photos", "kind": "custom", "status": "Succeeded" },
            { "step": 2, "title": "Approve the photos", "kind": "pause", "status": "Paused" }] }
```

### `GET /api/client/runs/{id}/events`

The same run as an [event stream](#event-streams): `status` at once and after each change, then `end`.

## The job draft

| Field | Required | Meaning |
| --- | --- | --- |
| `kind` | Yes | `spec`, `design`, `implement`, `test`, `review` or `custom`. Each computer's owner chooses the kinds it accepts. |
| `title` | Yes | 1 to 200 characters, shown in Tutti's job list |
| `prompt` | Yes | What the agent should do, up to 65,536 characters |
| `output` | No | `{ "format": "text" }` (the default) or `{ "format": "json", "schema": { … } }`; see [Output](#output) |
| `timeLimitSeconds` | No | 60 to 14,400. The agent is stopped after running this long and the job Fails with "Timed out after N s". Time in the queue does not count. |
| `repository` | No | `{ "url": "https://…", "ref": "main" }`: an `https://`, `ssh://` or `git@` address to work in |
| `callback` | No | `{ "url": "…", "secret": "…" }`; see [Callbacks](#callbacks) |
| `requiredCapabilities` | No | Up to 16, such as `"gpu"`: only a computer with all of them takes the job |
| `dependsOn` | No | Up to 32 IDs of your own jobs that must succeed first; until then the job is Blocked |
| `priority` | No | `low`, `normal` (the default) or `high` |
| `maxAttempts` | No | 1 to 5, 3 if left out: how often a job is run again after its computer is lost |
| `pushBranch` | No | `true` to push the branch the agent made |
| `localOnly` | No | Set `true` to keep execution, output and history on the receiving node. Defaults to `false`. A factory job cannot depend on a local job. |
| `dedupKey` | No | Up to 128 characters: while one of your jobs of the same kind with the same key is Blocked, Queued or Running, sending it again returns that job |

Any other field is refused with `400`.

## Statuses and waiting

| Status | Meaning |
| --- | --- |
| `Blocked` | Waiting for the jobs in `dependsOn` |
| `Queued` | Waiting for a computer |
| `Running` | An agent is working on it; `nodeName` names the computer |
| `Succeeded` | Done; `result.output` holds the output |
| `Failed` | The agent failed, timed out, or its output did not match its schema; `result.summary` says which |
| `Cancelled` | Cancelled; `cancelledBy` names the client, or is absent when the owner cancelled it in the Tutti app |

When no computer can take a queued job, the submit answer and `GET /api/jobs/{id}` carry `waiting: { reason, message }`, and the job stays Queued until one can, or you cancel it:

| `reason` | `message` |
| --- | --- |
| `no-computer-accepting` | No computer can take this job. None is accepting jobs. It stays queued until an owner turns on Accept jobs, or you cancel it. |
| `kind-not-accepted` | No computer can take this job. None accepts `<kind>` jobs. … |
| `missing-capabilities` | No computer can take this job. None has `<capabilities>`. … (`capabilities` lists them) |
| `no-agent` | No computer can take this job. None has a working agent. … |
| `agent-limit` | `<agent>` is at its usage limit. The job starts after the limit resets. (`agent`, and `until` when it is expected) |
| `agent-signed-out` | `<agent>` is signed out. The job starts after you sign in to it again. |
| `all-busy` | Every computer that can run this job is busy. It starts when one is free. |

Show `message` to your user as it is.

## Output

The agent writes its answer to the file named by `TUTTI_OUTPUT_FILE`. When it finishes, `result.output` holds that answer: a string for `text`, or a JSON value for `json`. A text job whose agent wrote nothing has its summary as the output.

With `"format": "json"` and a `schema` (JSON Schema, draft 2020-12, at most 64 KiB, with every `$ref` inside it), Tutti checks the output when the job ends. If it does not match, the job is Failed with the summary "The output does not match the schema", and `result.outputErrors` lists up to 20 `{ path, message }`, each with a JSON Pointer. The output is still in `result.output`, so you can use or log it.

## Event streams

The streams are [Server-Sent Events](https://html.spec.whatwg.org/multipage/server-sent-events.html): send `Accept: text/event-stream`, and read `event:` and `data:` lines until a blank line ends each event. A `: keepalive` comment comes after 20 s without events; if you hear nothing for a minute, connect again.

**The job event stream**, `GET /api/jobs/{id}/events`:

- `status` at once, then within 1 s of each change in status, computer, attempt or `waiting`. The last `status` carries `result`, with the output.
- `output` for each line the agent prints, `{ "line", "at" }`, in order, from whichever computer runs it. Add `?include=status` to leave these out.
- `end` when the job has ended; the stream then closes.
- **Resume.** Every event has an `id`. After a dropped connection, connect again with the last `id` you received in `Last-Event-ID` (a browser's `EventSource` sends it by itself) or as `?lastEventId=`. You get every event after it exactly once, and nothing before it. The stream sets `retry: 2000`. If the place can't be found, you get `reset` and the stream starts again from the beginning: clear what you showed.
- **In a browser.** `EventSource` can't send headers, so this stream also takes the token in its address, `?access_token=<token>`. Only the run stream does too, and Tutti's logs hide it.
- A token can hold 20 open streams; the 21st is `429`. Revoking the token closes its streams.

**The output stream**, `GET /api/jobs/{id}/output`: `snapshot` with every line so far as `{ "lines": [{ "at", "text" }] }`, then `output` with each batch of new lines, then `end`. It has no ids: each connection starts again with every line so far, so after a drop count the lines you have and skip that many. `tutti follow` reads this stream.

**The run stream**, `GET /api/client/runs/{id}/events`: `status` with the whole run at once and within about 1 s of each change, then `end`. It has no ids: after a drop, connect again and the first event is the run as it is then.

## Callbacks

Instead of waiting on a stream, a job can call your program when it ends. Add to the draft:

```json
"callback": { "url": "http://192.168.1.30:8787/tutti", "secret": "a long random string of your own" }
```

- `url` is `http` or `https`, at most 2048 characters, on this computer or the home network: a loopback, private, link-local or unique-local address, or a `.local` name. Any other address is `400` with the code `callback-url-not-local`.
- `secret` is 16 to 256 characters. Tutti keeps it only on the computer that takes the job, and never shows it again.

When the job ends, that computer posts JSON to `url`:

```json
{ "type": "job.succeeded", "jobId": "3b0e8c52-7d1f-4a96-b2e4-91c5f0a8d637", "status": "Succeeded",
  "result": { "summary": "Read 3 invoices", "exitCode": 0, "output": { "total": 3 } }, "occurredAt": "2026-12-20T18:03:41.77+00:00" }
```

`type` is `job.succeeded`, `job.failed` or `job.cancelled`. The request carries:

- `Tutti-Delivery: <uuid>`, the same on every try of one callback, so you can drop repeats;
- `Tutti-Signature: t=<unix seconds>,v1=<hex>`, where `v1` is the HMAC-SHA256, under your secret, of `<t>.<the raw body>`.

**Check the signature before you trust the body.** Take the raw bytes of the body as they arrived, before parsing them. Compute the HMAC-SHA256 of `t`, a dot and those bytes, with the secret as the key; compare it with `v1` in constant time; and refuse a `t` more than 5 minutes from now. In Python:

```python
import hashlib, hmac, time

def verify(secret: str, header: str, body: bytes) -> bool:
    parts = dict(p.split("=", 1) for p in header.split(","))
    expected = hmac.new(secret.encode(), parts["t"].encode() + b"." + body, hashlib.sha256).hexdigest()
    return hmac.compare_digest(expected, parts["v1"]) and abs(time.time() - int(parts["t"])) < 300
```

Answer with any `2xx` within 10 s. Otherwise Tutti tries again after 30 s, 1 min, 2 min and 4 min, 5 tries in all; `410 Gone` stops the tries. `GET /api/jobs/{id}` shows `callback: { url, state, attempts }`, where `state` is `waiting`, `sent`, `retrying` or `failed`. A revoked client's callbacks are not sent.

**A workflow run** takes the same `callback` in the body that starts it, and calls once the run is over, signed and tried again in the same way:

```json
{ "type": "run.succeeded", "runId": "b7e2f9a0-61c4-4d0b-a8f5-3c9d1e57ab26", "workflowId": "5a0c7d14-2b9e-4c33-8f61-0d7be2a94c58",
  "title": "Create a client gallery", "status": "Succeeded", "occurredAt": "2026-12-20T18:20:05.10+00:00" }
```

`type` is `run.succeeded`, `run.failed` or `run.cancelled`. If the owner resumes a run that had ended, it calls again when the run ends again, with a new `Tutti-Delivery`.

## Web apps and CORS

A web app on another address calls Tutti from the browser with a token, so Tutti must allow its origin. In the client's drawer under **Clients & network**, the owner adds each origin under **Allowed web origins**, such as `https://kitchen.local:5173`: scheme, host and port, no path, up to 10 per token.

- A preflight `OPTIONS` from an allowed origin answers `204` with `Access-Control-Allow-Origin`, `Access-Control-Allow-Methods: GET, POST` and `Access-Control-Allow-Headers: Authorization, Content-Type, Idempotency-Key, Last-Event-ID`, cached for 600 s.
- A request with an `Origin` passes only if that origin is in its own token's list. Its answer exposes `Location`, `Idempotency-Replayed` and `Retry-After`. Any other origin is `403`, "This web app's address is not allowed for this token. Add it in Tutti's Settings."
- Tutti never allows credentials: send the token in the `Authorization` header, or in the address of an event stream for `EventSource`.

The token sits in the page, so give a web app its own token, and keep it in `sessionStorage` rather than in the code.

## Certificates

Tutti serves HTTPS with a certificate from its own certificate authority, made when Tutti was installed. A client must trust that authority; never turn certificate checks off. Get the authority from **Clients & network**, then **Network**, then **Download certificate**, and check that its SHA-256 fingerprint matches the one shown there. Devices on the home network can also fetch it, before they trust Tutti, from `http://<name>.local/tutti-ca.crt` (DER) or `http://<name>.local/tutti-ca.pem` (PEM).

| Client | Trust `tutti-ca.pem` |
| --- | --- |
| curl | `curl --cacert tutti-ca.pem …`, or `export CURL_CA_BUNDLE=tutti-ca.pem` |
| Node.js | `NODE_EXTRA_CA_CERTS=tutti-ca.pem node app.js`, or `ca` in the request's TLS options |
| Python | `ssl.create_default_context(cafile="tutti-ca.pem")`; for `requests`, `verify="tutti-ca.pem"` or `REQUESTS_CA_BUNDLE` |
| `tutti` | `tutti --cacert tutti-ca.pem …`, or `export TUTTI_CA_CERT=tutti-ca.pem` |
| A browser or phone | Trust the authority on the device, as **Trust the certificate** in Tutti shows for Android, iPhone and iPad, and computers |

On the computer that runs Tutti, the installer asks you to trust the authority in the login keychain; once you have, curl and browsers there need nothing more.

### curl on macOS

macOS's own curl, `/usr/bin/curl`, reads the keychain. On the computer that runs Tutti it needs nothing more:

```sh
/usr/bin/curl -H "Authorization: Bearer $TUTTI_TOKEN" https://tutti.local/api/client
```

On another Mac, open `tutti-ca.crt` in Keychain Access, and under **Trust** choose **Always Trust**; or pass the file. curl from Homebrew uses OpenSSL and does not read the keychain, so it always needs the file:

```sh
curl --cacert tutti-ca.pem -H "Authorization: Bearer $TUTTI_TOKEN" https://my-mac.local:7443/api/client
```

### curl on Linux

Pass the file, or set `CURL_CA_BUNDLE` for a shell that only calls Tutti, since it replaces the usual authorities:

```sh
curl --cacert tutti-ca.pem -H "Authorization: Bearer $TUTTI_TOKEN" https://my-mac.local:7443/api/client
export CURL_CA_BUNDLE="$PWD/tutti-ca.pem"
```

To trust the authority for the whole computer, on Debian or Ubuntu:

```sh
sudo cp tutti-ca.pem /usr/local/share/ca-certificates/tutti-ca.crt
sudo update-ca-certificates
```

On Fedora, copy it to `/etc/pki/ca-trust/source/anchors/` and run `sudo update-ca-trust`.

### curl on Windows

Windows 10 and 11 include `curl.exe`. It asks whether a certificate was revoked, and Tutti's authority publishes no revocation list, so add `--ssl-no-revoke`. In PowerShell, type `curl.exe`: there, `curl` can be another command.

```powershell
curl.exe --ssl-no-revoke --cacert tutti-ca.pem -H "Authorization: Bearer $env:TUTTI_TOKEN" https://my-mac.local:7443/api/client
```

Or trust the authority for your Windows account once, then leave out `--cacert`:

```powershell
certutil -user -addstore Root tutti-ca.crt
curl.exe --ssl-no-revoke -H "Authorization: Bearer $env:TUTTI_TOKEN" https://my-mac.local:7443/api/client
```

### Node.js

Start Node with the authority in `NODE_EXTRA_CA_CERTS`: `fetch` and `node:https` then trust Tutti as well as the usual authorities. Node reads it once, when it starts, so set it outside your program:

```sh
NODE_EXTRA_CA_CERTS=tutti-ca.pem node app.mjs
```

Or trust Tutti for one request, with the authority in the request's TLS options; with `ca`, that request trusts only Tutti's authority:

```js
import https from 'node:https';
import { readFileSync } from 'node:fs';

https.get('https://my-mac.local:7443/api/client', {
  ca: readFileSync('tutti-ca.pem'),
  headers: { Authorization: `Bearer ${process.env.TUTTI_TOKEN}` },
}, (response) => response.pipe(process.stdout));
```

### Python

Give the standard library a context that trusts the authority; with `cafile`, it trusts only Tutti's:

```python
import ssl, urllib.request

context = ssl.create_default_context(cafile="tutti-ca.pem")
request = urllib.request.Request("https://my-mac.local:7443/api/client", headers={"Authorization": f"Bearer {token}"})
print(urllib.request.urlopen(request, context=context).read().decode())
```

With `requests`, pass the file as `verify=`, or set `REQUESTS_CA_BUNDLE`, which replaces the usual authorities for every request:

```python
requests.get("https://my-mac.local:7443/api/client", headers={"Authorization": f"Bearer {token}"}, verify="tutti-ca.pem")
```

```sh
export REQUESTS_CA_BUNDLE="$PWD/tutti-ca.pem"
```

## Errors

Tutti answers errors as [problem details](https://www.rfc-editor.org/rfc/rfc9457) in `application/problem+json`: `title` and `detail` in plain words, `errors` for invalid fields, and `code` for some. Only the gateway's `502` is plain text.

```json
{ "title": "The job draft is not valid", "status": 400,
  "errors": { "kind": ["Must be one of spec, design, implement, test, review, custom."], "title": ["Required."] } }
```

| Status | When |
| --- | --- |
| `400` | The body is not JSON, a field is not valid (`errors` names each), or the query is not valid |
| `401` | No token, or a token that is unknown, malformed or revoked: "This token is not valid. Ask the owner of the computer for a new one." |
| `403` | A route that tokens can't use, or a web app's origin that the token does not allow |
| `404` | This client has no such job, run or file, or the token may not start that workflow |
| `409` | Cancelling a job that has already finished, or starting a workflow on a computer that has left its factory |
| `413` | A body over 128 KiB |
| `421` | An address with another host name than Tutti's |
| `422` | An `Idempotency-Key` used before with a different body |
| `429` | 10 failed sign-ins from this address within 60 s (wait for `Retry-After`), or 20 open streams for this token |
| `500` | Something went wrong in Tutti; try again later |
| `502` | The gateway could not reach Tutti on that computer; it may be restarting |
| `503` | Tutti can't store jobs, reach the producing computer or verify a file. Try again later. |

| `code` | Meaning |
| --- | --- |
| `repository-url-scheme` | `repository.url` is not an `https://`, `ssh://` or `git@` address |
| `output-schema-invalid` | `output.schema` is not a valid JSON Schema (draft 2020-12) |
| `output-schema-external-ref` | `output.schema` has a `$ref` outside itself; Tutti never fetches a schema |
| `callback-url-not-local` | `callback.url` is not on this computer or the home network |
| `idempotency-key-invalid` | The `Idempotency-Key` header has other characters, or more than 128 |
| `idempotency-key-reused` | The `Idempotency-Key` was used before with a different body |
| `unknown-dependency` | A job in `dependsOn` does not exist, or another client sent it |
| `dependency-cycle` | `dependsOn` would make jobs wait for each other |
| `workflow-parameters-invalid` | A parameter of the workflow is missing, empty or unknown |

Retry `429` after `Retry-After`, and `502` and `503` after a pause. With an `Idempotency-Key`, retrying `POST /api/jobs` never makes a second job.

## Limits

| What | Limit |
| --- | --- |
| Request body | 128 KiB |
| Published files | 32 regular files per job, 16 MiB per file and 32 MiB combined |
| Title, prompt | 200 and 65,536 characters |
| Time limit | 60 to 14,400 s |
| Output | 256 KiB; a schema at most 64 KiB; at most 20 output errors |
| `dependsOn`, `requiredCapabilities` | 32 and 16 |
| `Idempotency-Key` | 1 to 128 characters, kept 24 hours for a job, and as long as the run for a workflow |
| Jobs per page | 1 to 200, 50 if left out |
| Open streams per token | 20 |
| Failed sign-ins | 10 per address within 60 s, then 60 s of `429` |
| Callback | `url` up to 2048 characters, `secret` 16 to 256; 5 tries |
| Web origins per token | 10 |
| Active tokens per computer | 50 |

## Examples

`npm test` runs every example against Tutti behind its gateway, with a certificate from a test authority.

### curl

[`examples/curl/`](examples/curl/) holds bash scripts that use curl and `jq`, which come with macOS; on Linux, install `jq`. Set three variables, then run the scripts from that folder:

```sh
export TUTTI_URL=https://my-mac.local:7443
export TUTTI_TOKEN=tutti_…
export TUTTI_CA_CERT=~/Downloads/tutti-ca.pem   # leave out if this computer trusts Tutti's authority
cd docs/client-api/examples/curl
./whoami.sh
```

| Script | What it does | What it prints |
| --- | --- | --- |
| [`tutti.sh`](examples/curl/tutti.sh) | Read by the others: checks the variables, and defines `api`, which sends the token from a file descriptor so it stays out of the list of running programs | Nothing |
| [`whoami.sh`](examples/curl/whoami.sh) | Checks the token | `Signed in as Invoice bot` |
| [`submit-text.sh`](examples/curl/submit-text.sh) `"<prompt>"` | Sends a text job, titled with the prompt's first line | The job's ID |
| [`submit-json.sh`](examples/curl/submit-json.sh) `<schema file> "<prompt>" [key]` | Sends a JSON job with a schema, such as [`total.schema.json`](examples/curl/total.schema.json), a 10-minute time limit and an `Idempotency-Key`, and tries again after a network error | The job's ID; the same ID again for the same key |
| [`list-jobs.sh`](examples/curl/list-jobs.sh) `[status]` | Lists your jobs, newest first, optionally only `active`, `done` or one status | `<job ID>  <status>  <title>`, one line per job |
| [`output.sh`](examples/curl/output.sh) `<job ID>` | Reads a job's output | The text as it is, or the JSON indented. A failed job also prints why on standard error; a job that has not ended prints `The job is Queued: it has no output yet.` there. Both exit 1. |
| [`cancel.sh`](examples/curl/cancel.sh) `<job ID>` | Cancels a job | `Cancel requested: <job ID> is <status>` |
| [`follow.sh`](examples/curl/follow.sh) `<job ID>` | Follows the job event stream until the job ends; after a dropped connection, it connects again with `Last-Event-ID` | Each line the agent prints, once, and each status, such as `[Running]`, on standard error |
| [`verify-signature.sh`](examples/curl/verify-signature.sh) `"<Tutti-Signature>" <body file>` | Checks a callback's signature with `openssl`, with your secret in `TUTTI_CALLBACK_SECRET` | `good signature`, or `bad signature` and exits 1 |

### Node.js

[`examples/node/`](examples/node/) holds examples for Node.js 20 or later, with no dependencies. Set `TUTTI_URL` and `TUTTI_TOKEN`, and `NODE_EXTRA_CA_CERTS` unless this computer trusts Tutti's authority:

```sh
export TUTTI_URL=https://my-mac.local:7443
export TUTTI_TOKEN=tutti_…
export NODE_EXTRA_CA_CERTS=~/Downloads/tutti-ca.pem
cd docs/client-api/examples/node
node submit-and-wait.mjs "Summarise README.md in five lines."
```

| Example | What it does | What it prints |
| --- | --- | --- |
| [`tutti.mjs`](examples/node/tutti.mjs) | Imported by the others: reads the variables; `api()` calls Tutti with `fetch` and throws Tutti's own words when it refuses; `run()` turns an error into one line and exit code 1 | Nothing |
| [`whoami.mjs`](examples/node/whoami.mjs) | Checks the token with `node:https`, trusting the authority in `TUTTI_CA_CERT`, if set, through the request's `ca` option | `Signed in as Invoice bot`. If Node trusts no authority for Tutti, it says to set `NODE_EXTRA_CA_CERTS` and exits 1. |
| [`submit-and-wait.mjs`](examples/node/submit-and-wait.mjs) `[--schema <file>] [--callback <url>] "<prompt>"` | Sends a job with a 10-minute time limit and an `Idempotency-Key`, tries again after a lost connection, and waits for the job to end. With `--callback`, the secret comes from `TUTTI_CALLBACK_SECRET`. | `Sent job <job ID>` and each status on standard error, then the output: text as it is, JSON indented, such as with [`total.schema.json`](examples/node/total.schema.json). If the job fails, it says why; if it fails or is cancelled, it exits 1. |
| [`follow.mjs`](examples/node/follow.mjs) `<job ID>` | Follows the job event stream; after a dropped connection, or a minute without a word, it connects again with `Last-Event-ID` | Each line the agent prints, once, and each status, such as `[Running]`, on standard error |
| [`callback-server.mjs`](examples/node/callback-server.mjs) `[port]` | Receives callbacks on port 8787 and checks each signature with `crypto.timingSafeEqual`, with your secret in `TUTTI_CALLBACK_SECRET`; a retry of a callback already handled is answered but not handled again | `Listening on port 8787`, then `<type> <job ID> <status>`, such as `job.succeeded … Succeeded`, for each callback. One that does not check out gets `401`, and it prints `bad signature`. |

### Python

[`examples/python/`](examples/python/) holds examples for Python 3.9 or later that use only the standard library. Set `TUTTI_URL` and `TUTTI_TOKEN`, and `TUTTI_CA_CERT` unless this Python trusts Tutti's authority:

```sh
export TUTTI_URL=https://my-mac.local:7443
export TUTTI_TOKEN=tutti_…
export TUTTI_CA_CERT=~/Downloads/tutti-ca.pem
cd docs/client-api/examples/python
python3 submit_and_wait.py "Summarise README.md in five lines."
```

| Example | What it does | What it prints |
| --- | --- | --- |
| [`tutti.py`](examples/python/tutti.py) | Imported by the others: reads the variables and makes an SSL context with `TUTTI_CA_CERT`; `api()` calls Tutti with `urllib.request` and raises Tutti's own words when it refuses; `run()` turns an error into one line and exit code 1 | Nothing |
| [`whoami.py`](examples/python/whoami.py) | Checks the token | `Signed in as Invoice bot`. If Python does not trust Tutti's certificate, it says to set `TUTTI_CA_CERT` and exits 1. |
| [`submit_and_wait.py`](examples/python/submit_and_wait.py) `[--schema <file>] [--callback <url>] "<prompt>"` | Sends a job with a 10-minute time limit and an `Idempotency-Key`, tries again after a lost connection, and waits for the job to end. With `--callback`, the secret comes from `TUTTI_CALLBACK_SECRET`. | `Sent job <job ID>` and each status on standard error, then the output: text as it is, JSON indented, such as with [`total.schema.json`](examples/python/total.schema.json). If the job fails, it says why; if it fails or is cancelled, it exits 1. |
| [`follow.py`](examples/python/follow.py) `<job ID>` | Follows the job event stream; after a dropped connection, or a minute without a word, it connects again with `Last-Event-ID` | Each line the agent prints, once, and each status, such as `[Running]`, on standard error |
| [`callback_server.py`](examples/python/callback_server.py) `[port]` | An `http.server` handler on port 8787 that checks each callback's signature with `hmac.compare_digest`, with your secret in `TUTTI_CALLBACK_SECRET`; a retry of a callback already handled is answered but not handled again | `Listening on port 8787`, then `<type> <job ID> <status>`, such as `job.succeeded … Succeeded`, for each callback. One that does not check out gets `401`, and it prints `bad signature`. |

### A web app

[`examples/web/`](examples/web/) is a small web app for a phone, tablet or computer, in plain HTML, CSS and JavaScript with no framework: [`index.html`](examples/web/index.html), [`app.css`](examples/web/app.css), whose class names follow BEM and whose colours are Tutti's, and [`app.js`](examples/web/app.js). It asks for Tutti's address and a token, and keeps them in `sessionStorage`, so they last until the tab is closed. It lists your jobs, sends a prompt, follows the job live with `EventSource`, shows the agent's lines and the result, and cancels a job. After a reload it signs in again and lists your jobs. It works from 320 px wide, in dark and light.

To try it from a phone:

1. On your computer, serve the folder on the home network, for example with `python3 -m http.server 5173 --directory docs/client-api/examples/web`.
2. In Tutti, under **Clients & network**, make a token for it, and add the folder's address, such as `http://192.168.1.30:5173`, under **Allowed web origins** (see [Web apps and CORS](#web-apps-and-cors)).
3. Turn on **Home network** under **Who can connect**, and trust Tutti's certificate on the phone, as **Trust the certificate** in Tutti shows.
4. On the phone, open `http://192.168.1.30:5173`, enter `https://my-mac.local:7443` and the token, and select **Connect**.

If the page says Tutti did not answer, the browser does not say why: check the address, that the phone trusts the certificate, and that the page's address is allowed for the token.

## The tutti command

`tutti`, installed with Tutti, is a client of this API for terminals and scripts. It reads the token only from `TUTTI_TOKEN`, and the address from `--url` or `TUTTI_URL` (`https://tutti.local` if neither is set).

```sh
export TUTTI_TOKEN=tutti_…
tutti submit "Summarise README.md in five lines."       # prints the job's ID
tutti submit --follow --format json --schema total.json "Count the invoices"
tutti submit --local-only "Review the release notes"
tutti jobs --status active
tutti wait <job ID>                                       # prints the output when the job ends
tutti follow <job ID>                                     # prints the agent's lines as it prints them
tutti cancel <job ID>
tutti workflows                                           # the saved workflows this token may start
tutti start "Create a client gallery" --param client="Harbour Studio"   # prints the run's ID
tutti start "Create a client gallery" --param client="Harbour Studio" --follow
tutti wait --run <run ID>                                 # prints the run as JSON when it ends
```

`tutti start` takes a workflow's ID or title and a `--param <name>=<value>` for each parameter. `--wait` and `--follow` wait for the run, as `tutti wait --run` and `tutti follow --run` do, and end with the same exit codes as for a job.

Use `--local-only` or set `"localOnly": true` in a job draft to keep the job on the node at the configured address. The job waits there if that computer is busy or paused. No factory peer receives it. Agents can still use their configured services and repositories. Omit the flag to use the factory.

Status changes and the agent's lines go to standard error, and the output alone to standard output, so `tutti wait <id> > total.json` keeps only the output. Exit codes: `0` done, `1` the job or run failed, `2` wrong usage, `3` token missing or refused, `4` refused by Tutti, `5` Tutti can't be reached or its certificate is not trusted, `6` it was cancelled, `7` `--timeout` reached, `130` stopped with Ctrl+C. Stopping `tutti` never cancels anything. `tutti --help` lists every option.
