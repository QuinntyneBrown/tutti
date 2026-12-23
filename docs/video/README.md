# Tutti videos

[Journey films](../issues/134-journey-films.md) follow [the product journeys](../journeys.md).
The text files are the source; the media is generated from them.

| # | Journey | Video | Runtime |
|---|---------|-------|---------|
| 01 | J13 · See the factory's computers | [01-see-the-factorys-computers](01-see-the-factorys-computers/README.md) | 1:30 |
| 02 | J02 · Create a factory | [02-create-a-factory](02-create-a-factory/README.md) | 1:16 |
| 03 | J03 · Join a factory | [03-join-a-factory](03-join-a-factory/README.md) | 1:12 |
| 04 | J04 · Leave a factory or rotate its secret | [04-leave-or-rotate](04-leave-or-rotate/README.md) | 1:18 |
| 05 | J05 · Configure this computer | [05-configure-this-computer](05-configure-this-computer/README.md) | 1:16 |
| 06 | J06 · Consent to accept jobs | [06-consent-to-accept-jobs](06-consent-to-accept-jobs/README.md) | 1:14 |
| 07 | J08 · Run a job on a free computer | [07-run-a-job](07-run-a-job/README.md) | 1:18 |
| 08 | J01 · Track implementation progress | [08-track-issues](08-track-issues/README.md) | 1:14 |
| 09 | J07 · Submit a job | [09-submit-a-job](09-submit-a-job/README.md) | 1:16 |
| 10 | J09 · Watch the job board live | [10-watch-the-board](10-watch-the-board/README.md) | 1:22 |
| 11 | J10 · Follow a job's live output | [11-follow-job-output](11-follow-job-output/README.md) | 1:22 |
| 12 | J11 · Cancel or retry a job | [12-cancel-or-retry](12-cancel-or-retry/README.md) | 1:20 |
| 13 | J12 · Run a multi-stage pipeline | [13-job-pipeline](13-job-pipeline/README.md) | 1:16 |
| 14 | J14 · Recover interrupted jobs | [14-recover-interrupted-jobs](14-recover-interrupted-jobs/README.md) | 1:12 |
| 15 | J15 · Stay in sync through network drops | [15-network-drops](15-network-drops/README.md) | 1:16 |
| 16 | J16 · Install the node service | [16-install-the-service](16-install-the-service/README.md) | 1:18 |
| 17 | J17 · Diagnose the factory | [17-diagnose-the-factory](17-diagnose-the-factory/README.md) | 1:28 |
| 18 | J18 · Connect a client program | [18-connect-a-client](18-connect-a-client/README.md) | 1:14 |
| 19 | J19 · Run jobs from a client program | [19-client-jobs](19-client-jobs/README.md) | 1:30 |
| 20 | J20 · Follow a client's job live | [20-follow-client-jobs](20-follow-client-jobs/README.md) | 1:30 |
| 21 | J21 · Use Tutti from a phone, tablet or another computer | [21-home-network](21-home-network/README.md) | 1:28 |
| 22 | J22 · Run jobs with the tutti command | [22-tutti-command](22-tutti-command/README.md) | 1:26 |
| 23 | J23 · Build a client from the docs | [23-client-examples](23-client-examples/README.md) | 1:30 |
| 24 | J24 · Build and run a workflow | [24-the-handoff](24-the-handoff/README.md) · [Watch](24-the-handoff/24-the-handoff.mp4) | 3:00 |

## Film 24

[The handoff](24-the-handoff/README.md) follows a failed deployment check through three
workflow wizards into a Mission Control design study. Watch the full film or open the
individual [walkthroughs](24-the-handoff/README.md#watch-one-part). The study runs
[offline](24-the-handoff/study.html) and in
[Magic Patterns](https://www.magicpatterns.com/os/dwmg5h7uEto7UKdTWDrc7E?file=ktzqMNGnqBXTypmW96b2KT).

This edition uses the Hugging Face Kokoro API, *Port of Spain Carnival Flow* from Pixabay,
Blender and the browser stage. It includes a separate transcript and has no captions.
Use its [build instructions](24-the-handoff/README.md#rebuild-the-film) to reproduce the mix and animated inserts.

## Films 01–23

- **Narrated** by Kokoro-82M from Hugging Face (`onnx-community/Kokoro-82M-v1.0-ONNX`), voice
  `af_heart`, run locally with `kokoro-onnx`: free, with no key.
- **Set to soca.** "En La Playa" from Pixabay ([credits](assets/music/CREDITS.md)) plays under the
  voice: 16 dB under it while someone speaks and 5 dB under it between lines.
- **Drawn in the browser.** [`assets/film-runtime.js`](assets/film-runtime.js) renders a Three.js
  scene with `WebGPURenderer` (WebGPU, or Three.js's WebGL 2 fallback). The scene has a 3D
  particle field, the Tutti ring as 3D computers with presence pulses, and 3D solids to illustrate
  points. HTML scenes go on top: screenshots in browser windows with a clicking cursor, code typed
  in from the real source, and labels and cards.
- **Swipe transitions** on the bar grid of the music. Every frame is a pure function of film time,
  so the builder can seek any frame.
- **Live captures.** Films refreshed for [134](../issues/134-journey-films.md) use the installed
  [Tutti app](https://tutti.local) and its [Issues Viewer](https://issues.tutti.local).
  The live node was already in a factory with one computer. The films use diagrams for other
  states, including onboarding, active jobs, failures and network partitions. Private values are
  concealed. Terminal and API examples illustrate the documented commands and responses.
- **No captions burned in.** `captions.vtt` sits beside the MP4.

1920×1080, 30 fps, H.264 with AAC audio.

### Folder

```
docs/video/NN-journey-name/
  narration.json   voice, BPM, scenes and their lines        (written)
  film.js          the scenes: HTML and their 3D poses        (written)
  slides.html      the page that plays the film               (written)
  shots.mjs        which pages to screenshot                  (written)
  script.md, README.md                                        (written)
  shots/           PNG screenshots and shots.js               (generated)
  timing.js, captions.vtt, NN-journey-name.mp3/.mp4           (generated)
```

### Recording the app

Use a trusted local installation with a joined node and a completed job. The capture scripts
open real pages and may fill unsent forms. They never submit a job or change membership.
Review every PNG for private information before publishing. Each film uses its own recorded
snapshot, so a later recording may show a different version or job count.

### Making one

Needs Node (root `npm ci` installs Playwright and Three.js; then `npx playwright install chromium`),
Python 3.10+ with `pip install kokoro-onnx numpy`, and ffmpeg with libx264. From the repository root:

```shell
node tools/video-record/record.mjs docs/video/NN-journey-name        # screenshots
python tools/video-audio/film_audio.py docs/video/NN-journey-name    # voice + music, timing.js
node tools/video-build/build.mjs docs/video/NN-journey-name --check  # schedule
node tools/video-build/build.mjs docs/video/NN-journey-name --frame 12 f.png
node tools/video-build/build.mjs docs/video/NN-journey-name --crf 25 # the MP4
```

To preview, serve the repository (any static server) and open `slides.html`, then click Play.
Remove the intermediate `narration.wav` after mixing. None of these tools runs in `npm test`.

Three.js (MIT, [licence](assets/vendor/THREE-LICENSE)) is vendored in `assets/vendor/`.
