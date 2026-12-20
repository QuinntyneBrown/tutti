# 01 · See the factory's computers (J13)

> **Runtime:** 1:30 · **Audience:** Tutti users and contributors · **Journey:** J13, 100% complete

**Video:** [01-see-the-factorys-computers.mp4](01-see-the-factorys-computers.mp4) · [Film page](slides.html) · **Audio:** [MP3](01-see-the-factorys-computers.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

The Computers panel ([L2-039](../../specs/L2.md#l2-039-computers-panel), issue
[051](../../issues/051-computers-strip.md)): the network ring, the computers table, presence and
liveness, peer states, live updates and opening a running job.

## Run sheet

| Time | Scene | On screen |
|------|-------|-----------|
| 0:00–0:10 | open | 3D ring flies in; "See the factory's computers" |
| 0:10–0:22 | ring | 3D ring: running, paused and offline nodes; links to peers running work; "3 jobs running" |
| 0:22–0:34 | table | Screen share of the computers table, with a cursor walking the rows |
| 0:34–0:46 | presence | 3D presence pulses every 2 s; one node goes silent, then suspect, then offline; `Presence.cs` thresholds typed in |
| 0:46–0:58 | states | Edge-state screen (incompatible) with Offline, Paused and Incompatible cards; 3D slot blocks |
| 0:58–1:10 | code | `peers-store.ts` typed in: reload on the `peers` scope |
| 1:10–1:20 | click | Factory page zooms in; cursor clicks a running job's title |
| 1:20–1:30 | close | The ring and the closing line |

## Sources on screen

| File | What |
|------|------|
| `docs/mocks/pages/factory/default.html`, `edge.html` | Screens (dark theme) |
| `backend/src/Tutti.Node/Presence/Presence.cs` | `SuspectAfter` 7 s and `OfflineAfter` 15 s |
| `frontend/projects/tutti/src/app/core/peers-store.ts` | Reload on the `peers` scope |

## Notes

- The screens come from the HTML mocks, not the running app. The mocks show CPU and latency
  values, but peers don't report those yet (L2-039), so the narration doesn't mention them.
