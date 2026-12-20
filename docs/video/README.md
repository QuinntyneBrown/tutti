# Tutti videos

One narrated explainer film for each completed journey in [`docs/journeys.md`](../journeys.md).
The text files are the source; the media is generated from them.

| # | Journey | Video | Runtime |
|---|---------|-------|---------|
| 01 | J13 · See the factory's computers | [01-see-the-factorys-computers](01-see-the-factorys-computers/README.md) | 1:30 |
| 02 | J02 · Create a factory | [02-create-a-factory](02-create-a-factory/README.md) | 1:30 |
| 03 | J03 · Join a factory | [03-join-a-factory](03-join-a-factory/README.md) | 1:26 |
| 04 | J04 · Leave a factory or rotate its secret | [04-leave-or-rotate](04-leave-or-rotate/README.md) | 1:20 |
| 05 | J05 · Configure this computer | [05-configure-this-computer](05-configure-this-computer/README.md) | 1:16 |
| 06 | J06 · Consent to accept jobs | [06-consent-to-accept-jobs](06-consent-to-accept-jobs/README.md) | 1:14 |
| 07 | J08 · Run a job on a free computer | [07-run-a-job](07-run-a-job/README.md) | 1:20 |

## What every video is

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
- **True.** Screens are the HTML mocks in `docs/mocks/`, which match the Magic Patterns design the
  app implements. Code is copied from the repository, and claims follow `docs/specs/`.
- **No captions burned in.** `captions.vtt` sits beside the MP4.

1920×1080, 30 fps, H.264 with AAC audio.

## Folder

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

## Making one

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
None of these tools runs in `npm test`.

Three.js (MIT, [licence](assets/vendor/THREE-LICENSE)) is vendored in `assets/vendor/`.
