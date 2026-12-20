# 20 · Follow a client's job live (J20)

> **Runtime** 1:30 · **Audience** Tutti users and contributors · [J20](../../journeys.md) · [Issue 154](../../issues/154-film-j20.md)

[Watch the video](20-follow-client-jobs.mp4) · [Film page](slides.html) · [Audio](20-follow-client-jobs.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

The recorded job has no callback and its output text is hidden. Event stream headers, replay and delivery attempts are examples.

## Run sheet

| Time | Scene | On screen |
| --- | --- | --- |
| 0:00–0:10 | Journey 20 | Follow a client job |
| 0:10–0:22 | Event stream · example | Open the stream |
| 0:22–0:34 | Job details · private lines hidden | Separate progress from results |
| 0:34–0:46 | Resume · example | Continue after a disconnect |
| 0:46–0:58 | Job details · existing job | Find the callback section |
| 0:58–1:10 | Receiver · illustrated | Verify the delivery |
| 1:10–1:20 | Delivery · retry schedule | Watch the attempts |
| 1:20–1:30 | Journey 20 · remember | Resume streams. Check callbacks. |

## Sources

[Live installation](https://tutti.local) · [Capture instructions](shots.mjs) · [Series build](../README.md#making-one)

[output](shots/output.png) · [callback](shots/callback.png)

- [L2-070 · Job event stream for clients](../../specs/L2.md#l2-070-job-event-stream-for-clients)
- [L2-071 · Live output on the job event stream](../../specs/L2.md#l2-071-live-output-on-the-job-event-stream)
- [L2-072 · Resume a stream without missing events](../../specs/L2.md#l2-072-resume-a-stream-without-missing-events)
- [L2-073 · Signed callbacks](../../specs/L2.md#l2-073-signed-callbacks)
- [L2-074 · Callback retries](../../specs/L2.md#l2-074-callback-retries)

[Client API guide](../../client-api/README.md) · [OpenAPI](../../client-api/openapi.yaml) · [Example clients](../../client-api/examples/)
