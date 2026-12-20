# Output from remote computers

## Overview

When the job detail drawer opens a job that runs on a peer, this node asks that peer for the job's output and passes it to the browser with the same events as local output: `snapshot`, `output` for each batch of new lines, and `end`. New lines reach the drawer within 2 s (L2-038 AC1). The subscription is leased: the subscriber renews it while the drawer is open and cancels it when the drawer closes, and the peer drops it if the renewals stop.

- **subscription** — one open output stream from one subscriber, with its own ID, so two drawers on the same job get their own snapshots
- **frame** — one piece of output, sent as a `TransferKind.Output` transfer (L2-015)
- **lease** — how long a subscription lives without a renewal: 15 s

## Description

- **Finding the runner** — `OutputEndpoint` streams locally when the run is active on this node. Otherwise `RunnerOf` picks an online or suspect peer whose announcement lists the job in `RunningJobs` (L2-008), or the peer the ledger says claimed a running job. With neither, and no job in the ledger, it answers `404`.
- **Messages** — `SubscribeOutput(subscription, jobId, renew)` (type 30) and `UnsubscribeOutput(subscription)` (type 31) are directed messages (L2-014): acknowledged, retried and acted on once. A renewal only extends a live subscription and never starts one, so a late renewal cannot restart a finished stream.
- **`RemoteOutputPublisher`** (peer side, `Output/RemoteOutput.cs`) — on a new subscription it subscribes to `OutputLog` and pumps frames to the subscriber's address: the recorded lines in frames of at most 512 KiB of text (the first is `snapshot`, even when empty), then each batch of new lines as `output`, then `end` when the run finishes. Frames go one at a time, each waiting for `TransferComplete`, so they arrive in order and batches grow while one is in flight. A watchdog ends the subscription when its lease runs out; an `UnsubscribeOutput`, the end of the run or a failed transfer ends it too.
- **`RemoteOutputClient`** (this node) — `OpenAsync` registers a channel under (peer, subscription), sends `SubscribeOutput` and returns `null` if the peer does not acknowledge it. It renews every 5 s; a renewal the peer does not acknowledge completes the channel, so the browser gets `end`. Completed `Output` transfers are parsed with `OutputFrame.Parse`, which refuses anything that isn't a frame, and handed to the matching channel. Disposing the stream removes the channel and sends `UnsubscribeOutput`.
- **`RemoteOutputAttachment`** — a hosted service that attaches the publisher and the client to each membership's mesh through the new `MeshSession.Changed` event (and to the current one at start).
- **Endpoint** — the remote branch writes each frame as its SSE event, keepalive comments every 15 s, and `end` when the frame says so or the peer goes away. If the peer does not answer the subscription, the endpoint falls back to what this node recorded, then `end`. The browser side (`JobDetailStore`, the output panel) is unchanged.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [`L2-038`](../../../specs/L2.md#l2-038-job-detail-drawer) | [`L1-012`](../../../specs/L1.md#l1-012-web-user-interface) | AC1: given a job running on a peer, when the drawer is open, then new output lines appear within 2 s of the agent writing them. The output is streamed from the node running the job through `GET /api/jobs/{id}/output`, fed by `SubscribeOutput` and chunked transfers. |
| [`L2-014`](../../../specs/L2.md#l2-014-reliable-directed-messages) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | `SubscribeOutput` is a directed message. |
| [`L2-015`](../../../specs/L2.md#l2-015-chunked-payload-transfer) | [`L1-004`](../../../specs/L1.md#l1-004-peer-to-peer-messaging-protocol) | Output travels as chunked transfers. |

## Diagrams

### System context

This node asks the peer; the peer sends the output back.

![System context — Output from remote computers](diagrams/c4-context.png)

### Containers

The browser sees one endpoint, whoever runs the job.

![Containers — Output from remote computers](diagrams/c4-container.png)

### Components

The publisher and client attach to each membership's mesh.

![Components — Output from remote computers](diagrams/c4-component.png)

### Classes

Two messages and one frame shape.

![Classes — Output from remote computers](diagrams/class.png)

### Stream a peer's output

Subscribe, snapshot, live frames with renewals, end, unsubscribe.

![Stream a peer's output — Output from remote computers](diagrams/sequence.png)

## Notes

- Until ledger replication ([044](../../../issues/044-replicate-ledger-events.md)), a job created on a peer is not in this node's ledger, so the drawer shows "Job not found" for it even though its output can be streamed; jobs claimed by peers (050) are in the ledger with the peer as their node.
- Plain-text `GET /api/jobs/{id}/output` (no `Accept: text/event-stream`) still returns only what this node recorded.
