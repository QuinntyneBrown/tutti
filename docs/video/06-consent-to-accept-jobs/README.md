# 06 · Consent to accept jobs (J06)

> **Runtime:** 1:14 · **Audience:** Tutti users and contributors · **Journey:** J06, 100% complete

**Video:** [06-consent-to-accept-jobs.mp4](06-consent-to-accept-jobs.mp4) · [Film page](slides.html) · **Audio:** [MP3](06-consent-to-accept-jobs.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

Owner consent to run work ([L2-049](../../specs/L2.md#l2-049-owner-consent-to-run-work), issue
[048](../../issues/048-owner-consent.md)): a new member accepts no jobs until its owner turns accepting on
and confirms the risk, and agents run as the owner's own user.

## Run sheet

| Time | Scene | On screen |
|------|-------|-----------|
| 0:00–0:10 | open | The 3D ring |
| 0:10–0:20 | off | This computer greyed out; 3D jobs pass it by |
| 0:20–0:28 | toggle | Settings drawer; cursor on Accept jobs |
| 0:28–0:40 | dialog | "Let Studio run jobs on this computer?" zooms in; cursor on I understand, accept jobs |
| 0:40–0:52 | promise | Job folder, keys stay here, pause at any time |
| 0:52–1:04 | process | `ProcessRunner.StartInfo`: no shell, no elevation |
| 1:04–1:14 | close | The ring |

## Sources on screen

| File | What |
|------|------|
| `docs/mocks/dialogs/node-settings/default.html`, `docs/mocks/dialogs/accept-jobs/default.html` | Screens (dark theme) |
| `backend/src/Tutti.Node/Adapters/ProcessRunner.cs` | `StartInfo` |
