# 07 · Run a job on a free computer (J08)

> **Runtime:** 1:20 · **Audience:** Tutti users and contributors · **Journey:** J08, 100% complete

**Video:** [07-run-a-job.mp4](07-run-a-job.mp4) · [Film page](slides.html) · **Audio:** [MP3](07-run-a-job.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

Queuing a job, the claim protocol ([L2-023](../../specs/L2.md#l2-023-claim-protocol), issue
[050](../../issues/050-claim-protocol.md)), the isolated workspace ([L2-029](../../specs/L2.md#l2-029-isolated-job-workspace),
issue [015](../../issues/015-isolated-job-workspace.md)) and running the agent
([L2-030](../../specs/L2.md#l2-030-run-the-agent), issues [016](../../issues/016-local-worker-runs-agent.md) and
[018](../../issues/018-push-job-branch.md)).

## Run sheet

| Time | Scene | On screen |
|------|-------|-----------|
| 0:00–0:10 | open | A 3D job drops into the ring |
| 0:10–0:22 | queue | The New job dialog; cursor on Queue job |
| 0:22–0:34 | claim | Three free computers pulse their claim intents |
| 0:34–0:46 | winner | `JobWorker.Winner`: lowest (HLC, node ID) |
| 0:46–0:58 | workspace | Workspace folder, git clone, agent start |
| 0:58–1:10 | result | The succeeded job: output, exit code 0, `tutti/` branch |
| 1:10–1:20 | close | The ring |

## Sources on screen

| File | What |
|------|------|
| `docs/mocks/dialogs/new-job/default.html`, `docs/mocks/dialogs/job-detail/succeeded.html` | Screens (dark theme) |
| `backend/src/Tutti.Node/Worker/JobWorker.cs` | `Winner` |
