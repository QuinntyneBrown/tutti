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
| 0:22–0:34 | table | Screen share of the computers table, with a one free local slot |
| 0:34–0:46 | presence | 3D presence pulses every 2 s; one node goes silent, then suspect, then offline; `Presence.cs` thresholds typed in |
| 0:46–0:58 | states | Offline, Paused and Incompatible cards; 3D slot blocks |
| 0:58–1:10 | code | `peers-store.ts` typed in: reload on the `peers` scope |
| 1:10–1:20 | click | Select a job row to open its page |
| 1:20–1:30 | close | The ring and the closing line |

## Sources on screen

| File | What |
|------|------|
| [Installed factory](https://tutti.local/jobs) | Computers panel and job row with private fields hidden |
| `backend/src/Tutti.Node/Presence/Presence.cs` | `SuspectAfter` 7 s and `OfflineAfter` 15 s |
| `frontend/projects/tutti/src/app/core/peers-store.ts` | Reload on the `peers` scope |

## Notes

The three-job ring illustrates a busy network. The recorded node has one free slot and no peers.
