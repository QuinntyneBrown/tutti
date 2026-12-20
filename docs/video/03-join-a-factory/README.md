# 03 · Join a factory (J03)

> **Runtime:** 1:26 · **Audience:** Tutti users and contributors · **Journey:** J03, 100% complete

**Video:** [03-join-a-factory.mp4](03-join-a-factory.mp4) · [Film page](slides.html) · **Audio:** [MP3](03-join-a-factory.mp3) · [Transcript](script.md) · [Captions](captions.vtt)

## What it shows

Joining with a code ([L2-005](../../specs/L2.md#l2-005-show-and-use-a-join-code), issues
[039](../../issues/039-join-codes-and-joining.md) and [040](../../issues/040-welcome-create-and-join.md)),
the encrypted envelope ([L2-011](../../specs/L2.md#l2-011-message-envelope-and-encryption)) and
the "No peers found yet" ring.

## Run sheet

| Time | Scene | On screen |
|------|-------|-----------|
| 0:00–0:10 | open | A new 3D computer flies in and takes its place on the ring |
| 0:10–0:22 | paste | Click-through: Join, paste the code, Join |
| 0:22–0:34 | code | `JoinCode.Encode` typed in; the grouped code |
| 0:34–0:44 | invalid | "That join code isn't valid. Check it and try again." |
| 0:44–0:54 | limit | 3D blocks count five failures; 429 with Retry-After |
| 0:54–1:06 | mesh | 3D ring with pulses; the datagram layout and the HKDF mesh key |
| 1:06–1:16 | alone | The factory page zooms to "No peers found yet" |
| 1:16–1:26 | close | Online on every peer within 5 s |

## Sources on screen

| File | What |
|------|------|
| `docs/mocks/pages/welcome/default.html`, `docs/mocks/dialogs/join-factory/default.html`, `invalid.html`, `docs/mocks/pages/factory/alone.html` | Screens (dark theme) |
| `backend/src/Tutti.Node/Factory/JoinCode.cs` | `Alphabet` and `Encode` |
| `docs/specs/L2.md` L2-011 | Datagram layout and `tutti-mesh-v1` key |

## Notes

- The join code shown is the made-up one from the mock, not a real secret.
