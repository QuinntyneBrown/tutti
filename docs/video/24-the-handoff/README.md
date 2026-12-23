# 24 · The handoff

**3 minutes** · For workflow authors, operators and product designers · [J24](../../journeys.md) · [Issue 276](../../issues/276-film-j24.md)

[![A magnifying glass finds job 31 in a stack of reports](poster.jpg)](24-the-handoff.mp4)

[Watch the film](24-the-handoff.mp4) · [Play by chapter](slides.html) · [Narration](24-the-handoff.mp3) · [Transcript](script.md)

At 10:15, two jobs are running and one is waiting. The deployment check failed two minutes earlier. Would the engineer picking up the shift notice it?

Follow the same incident through three **Run workflow with wizard** sessions. Use the first workflow to write the handoff, the second to decide which fault belongs at the top, and the third to test a design. Then try the result in [Magic Patterns](https://www.magicpatterns.com/os/dwmg5h7uEto7UKdTWDrc7E?file=ktzqMNGnqBXTypmW96b2KT) or [offline](study.html).

## Watch one part

Choose **Download individual walkthroughs** in the [player](slides.html) or open any of the files below. Each includes narration and music. The workflow cuts have their own closing logo. The dashboard cut opens with the incident.

| Walkthrough | Time | What you can do afterwards |
| --- | --- | --- |
| [Read for Context](chapters/01-read-for-context.mp4) | 0:42 | Give the next engineer the missing facts and one safe action. |
| [Hill Climb on My Judgment](chapters/02-hill-climb-on-my-judgment.mp4) | 0:43 | Define the cost of a mistake and reserve fresh cases for comparison. |
| [Principal Engineer](chapters/03-principal-engineer.mp4) | 0:31 | Check an AI suggestion and turn it into a measurable experiment. |
| [Release Watch](chapters/04-release-watch.mp4) | 1:02 | Duplicate Overview, customize a tile and test whether its settings survive a switch. |

## Try the handoff

Open [the offline study](study.html) directly in a browser or [skip to the finished layout](study.html#release-watch). In the [Magic Patterns copy](https://www.magicpatterns.com/os/dwmg5h7uEto7UKdTWDrc7E?file=dvtNsAn1JP9mP2Cn2zdumq), choose **Fresh board** to start from the beginning or **Release Watch** to inspect the result.

1. At 1280 × 720, start on **Home lab** with **Overview** at the top. Look for **#31 · Check deployment target**. Scroll down to open it, close it, and scroll back to the top.
2. Open **Overview** and choose **Duplicate dashboard**. Enter **Release Watch** and select **Create copy**. Both dashboards use the same jobs on Home lab.
3. Choose **Edit layout**. Select **Events**, choose **Faults**, and set **Tile title** to **Release alerts**.
4. Drag the six-dot handle to the first position. The up arrow moves it one position at a time. Choose **Wide**, then **Save layout**.
5. Press **J** to start sample job #34. The counters move from two active and one waiting to three active and none waiting.
6. Switch to **Overview** and back to **Release Watch**. Check the title, filter, order and width. Open **#31** once, without scrolling.

The two dashboards share sample activity. Their layouts are independent. Changes last until you reload or reset the study. Only controls used in the exercise are interactive. Menus, charts and unrelated actions in the source captures supply context.

## What to enter in the wizards

[inputs.json](inputs.json) contains all 15 questions and answers, including the practice and unseen cases. The table shows which decision to carry into the design from each workflow.

| Workflow | Key question | What to take to the design |
| --- | --- | --- |
| Read for Context | What changed since the last green checks? | At 10:13 UTC job #31 failed. Inspect it before retrying because acceptance is uncertain. A fresh reader should be able to identify the job and the next step. |
| Hill Climb on My Judgment | Which fault should lead? | A missed blocker costs 5. A false alarm costs 1. Give the lead position to an unresolved release blocker. Leave a recovered retry in history. |
| Principal Engineer | How can we check the improvement? | On identical data at 1280 × 720, count clicks and scrolls from a loaded view to the correct detail. Require a visible queue and retained filters. |

The Hill Climb scene scores three **illustrative** decision lists against six practice answers. [edit.js](edit.js) calculates each cost from the matrix in the wizard. Version 1 costs 12, version 2 costs 1 and version 3 costs 5. The four B cases are reserved for testing with and without the winning rule. The film claims no result on those unseen cases.

This is a comparison of interface paths. The [browser rehearsal](rehearse.mjs) checks the scroll, the 17 filmed gestures, the retained settings and the job identity. It measures no human reaction times.

## Use the results in Magic Patterns

The [original Live screen](https://www.magicpatterns.com/os/dwmg5h7uEto7UKdTWDrc7E?file=oquEHxdkgfpHqpiGKioMaj) already has a layout editor. The [J24 page](https://www.magicpatterns.com/os/dwmg5h7uEto7UKdTWDrc7E?file=o5RNpCWmxDXiLyevRPu3WW) contains a separate working copy of the design exercise. To explore another variation, duplicate Live and adapt this brief.

> On the Home lab board, keep Overview and add a named dashboard called Release Watch. Store each dashboard’s tile titles, sizes, order and filters independently. Keep the same job feed in both.
>
> Start from Events. Filter to faults, rename the tile Release alerts and make it full width above Job counts. Let me edit the title, move tiles with a handle or position controls, choose the width, and save or cancel.
>
> Show the unresolved deployment failure first. Include job #31, 10:13 UTC and the instruction to inspect Tutti before retrying. Keep recovered retries in history. Show a job starting while the layout is open.
>
> At 1280 × 720 I should be able to open #31 in one click from Release Watch with no scrolling and with the queue visible. When I return from Overview, my edits should still be there.

## Run sheet

| Time | On screen | What to watch for |
| --- | --- | --- |
| 0:00–0:11 | Clock and original Live screen | Two active, one waiting. The failure is below the fold. |
| 0:11–0:19 | Mission Control and the workflow list | Three templates tackle a single handoff. |
| 0:19–0:35 | Read for Context | Choose the template and start the wizard. Identify the reader. |
| 0:35–0:52 | Evidence and review | Record the last green result, the failed check and the decision. |
| 0:52–0:59 | Draft handoff | Connect the failure to the job and the next action. |
| 0:59–1:13 | Hill Climb on My Judgment | Set the decision, open the tooltip and check the 5-to-1 costs. |
| 1:13–1:24 | Case inputs and review | Keep examples, answers and unseen cases separate. |
| 1:24–1:40 | Practice scores and unseen cases | Compare proposed rules. Keep the recovered retry in history. |
| 1:40–1:50 | Principal Engineer | Set up identical tasks on the two layouts. |
| 1:50–2:06 | Suggestion, quality bar and preview | Read the proposed answer before accepting it. Inspect prompts before starting. |
| 2:06–2:09 | Test targets | One click, zero scrolls, queue visible. |
| 2:09–2:16 | Magic Patterns | Combine the three decisions and work on a copy. |
| 2:16–2:25 | Home lab | Duplicate Overview and name the copy Release Watch. |
| 2:25–2:32 | Edit layout | Select Events, show faults and rename the tile. |
| 2:32–2:38 | Layout preview | Drag, resize and save. |
| 2:38–2:46 | Shared activity | Check the new counts and switch dashboards twice. |
| 2:46–3:00 | Handoff replay | Find #31 and open the failed check in one click. |

## What was recorded

| Source | Use |
| --- | --- |
| [Tutti wizard](../../workflows/README.md#configure-a-wizard) · [capture script](shots.mjs) | Production Angular components, three existing template definitions and the fictional answers above. |
| [Live](shots/home.png) · [Faults](shots/faults-live.png) · [original layout editor](shots/layout.png) | Reference captures from the Mission Control Magic Patterns design. |
| [Overview](shots/overview.png) · [Release Watch](shots/release-watch.png) · [Job #31](shots/job-31.png) | Captures from the separate Magic Patterns study. The film stages the copy gesture and animates the [interactive study](study.js) between captures. |
| [3D scenes](studio.py) · [camera](film.js) · [edit](edit.js) | Five original Blender inserts, camera moves, click targets and swipe transitions. |

The wizard recording intercepts all requests. It verifies the values submitted by **Start run** for each workflow without dispatching jobs. The browser suggestion is fixed for the shoot. The draft and scores are worked examples. The design is a proposal. No production Mission Control software or dashboard data was changed.

In a real run, review the selected steps and every prompt before sending work to a worker. Browser AI depends on model availability. The questions, hints, tooltips and manual answers also work without a model.

## Rehearse with your own templates

Watching the films and opening the offline study need only the checked-out files and a browser with H.264 playback. The following steps are optional. They use Node.js 24 and the repository's Playwright installation.

Place **trusted exports** of the three templates in a private directory outside the checkout. Name the files `Read for Context.workflow.json`, `Hill Climb on My Judgment.workflow.json` and `Principal Engineer.workflow.json`. Run these commands from the repository root.

```sh
npm ci
npx playwright install chromium firefox webkit
cd docs/video/24-the-handoff
node rehearse.mjs
node shots.mjs "$HOME/Downloads/tutti-templates" --prepare
```

The last command checks the card counts and the parameter names and writes guided copies with the sample answers in `../.cache/24-the-handoff/rehearsal/`. It leaves the originals alone. Keep those copies private. They still contain your original workflow prompts. Open one with **Upload workflow**, check the guidance, and select **Run workflow with wizard**. Stop at review to avoid dispatching work.

To re-record the Tutti shots against the compiled app, build it from the repository root first. Use sanitized exports and review every image before publishing it.

```sh
npm --prefix frontend ci
npm --prefix frontend run build
node docs/video/24-the-handoff/shots.mjs "$HOME/Downloads/tutti-templates"
```

## Voice, music and credits

- [Kokoro on Hugging Face](https://huggingface.co/spaces/Nymbo/Kokoro-TTS) supplied 23 spoken takes through its Gradio API. The voice is `af_heart`. [voice.mjs](voice.mjs) sends the public narration only. It uses pronunciation hints for Tutti and Read for Context.
- [Port of Spain Carnival Flow by u_98673jp944](https://pixabay.com/music/folk-port-of-spain-carnival-flow-330709/) is the soca track. See the [Pixabay Content License](https://pixabay.com/service/license-summary/). Download the source separately to rebuild the soundtrack. The repository includes the music mixed into the films and a voice-only MP3.
- The [Inter](fonts/Inter-OFL.txt) and [JetBrains Mono](fonts/JetBrainsMono-OFL.txt) Latin fonts come from the project's Fontsource packages. Both are bundled under the SIL Open Font License so the player and study work offline.
- [score.py](score.py) arranges 84 bars at 112 BPM, lowers the music under speech and adds synthesized clicks, chimes, impacts and directional swipes. The stereo master targets −16 LUFS.
- The MP4s use 1920 × 1080 H.264 at 30 fps, BT.709 color and 48 kHz AAC stereo. Each cut is encoded directly from the original frames with libx264 at CRF 16. The full film includes five chapter markers. There are no burned-in captions or subtitle tracks. [script.md](script.md) is the standalone transcript.

## Rebuild the film

The player works offline. The production commands below need the root packages installed above, Python 3.12, FFmpeg with libx264 and ffprobe, and Blender 5.3. Use the included screen captures to rebuild without any workflow exports. Run from `docs/video/24-the-handoff`.

```sh
node voice.mjs --dry-run
node ../../../tools/video-build/build.mjs . --check
node ../../../tools/video-build/build.mjs . --frame 148.8 /tmp/tutti-layout.png
```

For new audio takes, the next block uses the Hugging Face Space over the network. Verify that the script is safe to send. The recorder caches takes by their spoken text, speed and voice. The music file is checked by SHA-256 before mixing. A change in recording length may require adjusting the edit.

```sh
python3.12 -m venv ../.cache/24-the-handoff/audio-env
. ../.cache/24-the-handoff/audio-env/bin/activate
python -m pip install numpy scipy pyloudnorm soundfile
node voice.mjs --synthesize
python score.py --music "$HOME/Downloads/u_98673jp944-port-of-spain-carnival-flow-330709.mp3"
```

For a full render, keep several GB free for the image sequences. Blender uses Metal on macOS. Append `--cpu` to the Blender command for a CPU render. The standard library frame check uses stills so it can run without the full sequence. The following production steps render the moving inserts and mix in the entire soundtrack.

```sh
for shot in clock context climb engineer ident; do
  blender --background --factory-startup --python-exit-code 1 --python studio.py -- "$shot" || exit 1
done
for still in clock/0066 context/0119 climb/0110 engineer/0098 ident/0107; do
  ffmpeg -v error -y -i "../.cache/24-the-handoff/plates/$still.png" -q:v 2 -frames:v 1 "stills/${still%/*}.jpg"
done
node render.mjs --poster --at 0 --dir poster --masters
ffmpeg -v error -y -i ../.cache/24-the-handoff/poster/00000.png -q:v 2 -frames:v 1 poster.jpg
node render.mjs --frames --masters --jobs 3
node render.mjs --frames --from 0 --to 64 --dir left --tail 1
node render.mjs --frames --from 0 --to 64 --dir right --tail 2
node pack.mjs
```

Rendering resumes at missing frames. Without `--masters`, frame sequences go into `proxy-frames` and use still images for the inserts. After changing the art or timing, move the affected `plates`, `frames`, `left` or `right` directories out of `../.cache/24-the-handoff/` before rebuilding. `pack.mjs` verifies the frame counts, audio duration and chapter names, then decodes each MP4 before replacing it. Pass `0` to build only the full film or `1` through `4` for one standalone cut.

## References

[Wizard setup](../../workflows/README.md#configure-a-wizard) · [Parameter behavior](../../specs/L2.md#l2-094-workflow-parameters) · [Workflow files](../../specs/L2.md#l2-098-upload-and-download-workflows) · [Run wizard](../../specs/L2.md#l2-259-workflow-run-wizard) · [Implementation and tests](../../issues/275-workflow-wizard.md)
