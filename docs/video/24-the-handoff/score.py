"""Time the accepted Hugging Face takes. Score the film at 112 BPM, 30 fps."""

import argparse
import hashlib
import json
import math
from pathlib import Path
import subprocess
import numpy as np
import pyloudnorm as pyln
import soundfile as sf
from scipy import signal, ndimage

root = Path(__file__).resolve().parent
cache = root.parent / ".cache" / root.name
rate = 48000
beat = 60 / 112
bar = 4 * beat
fps = 30
bars = [3, 2, 4, 3.5, 4, 4, 4, 3, 3.5, 3, 4, 5, 3.5, 5, 4, 4.5, 3.5, 4, 3.5, 2.5, 4, 3, 3.5]
leads = [
    1.27,
    0.63,
    0.58,
    0.88,
    0.56,
    0.65,
    0.62,
    0.36,
    0.8,
    0.54,
    0.60,
    0.53,
    0.71,
    0.72,
    0.62,
    0.63,
    0.65,
    0.44,
    0.5,
    0.74,
    0.77,
    0.73,
    0.61,
]
cuts = ["context", "climb", "engineer", "patterns"]
duration = sum(bars) * bar
count = round(duration * rate)
meter = pyln.Meter(rate)
rng = np.random.default_rng(24)


def sample(s):
    return round(s * rate)


def amp(db):
    return 10 ** (db / 20)


def level(x, db):
    return x * amp(db - meter.integrated_loudness(x))


def filt(x, freq, mode):
    return signal.sosfilt(signal.butter(2, freq, mode, fs=rate, output="sos"), x, axis=0).astype("f")


def ramp(x, t1, t2):
    x[: sample(t1)] *= np.linspace(0, 1, sample(t1)).reshape((-1,) + (1,) * (x.ndim - 1))
    x[-sample(t2) :] *= np.linspace(1, 0, sample(t2)).reshape((-1,) + (1,) * (x.ndim - 1))
    return x


def take(path):
    x, sr = sf.read(path, dtype="float32")
    assert sr == 24000 and x.ndim == 1
    active = np.flatnonzero(abs(x) > 0.0035)
    x = x[max(0, active[0] - 1850) : active[-1] + 2650]
    y = signal.resample_poly(x, 2, 1)
    y = filt(y, 74, "highpass")
    y -= 0.084 * filt(y, [180, 336], "bandpass")
    y += 0.054 * filt(y, [1900, 3740], "bandpass")
    y = level(y, -18.2)
    envelope = np.sqrt(np.maximum(0, ndimage.uniform_filter1d(y * y, sample(0.065))))
    y *= np.minimum(1, (amp(-16.4) / (envelope + 0.0001)) ** 0.49)
    return ramp(level(y, -18.8), 0.012, 0.018)


def voiceover():
    spec = json.loads((cache / "takes.json").read_text())
    assert len(spec["takes"]) == len(bars) == len(leads)
    voice = np.zeros(count, dtype="f")
    scenes, lines = [], []
    cursor = 0
    for line, n, lead in zip(spec["takes"], bars, leads):
        start = cursor * bar
        dur = n * bar
        t = start + lead
        y = take(cache / line["file"])
        end = t + len(y) / rate
        if end > start + dur - 0.07:
            raise RuntimeError(line["id"] + " overruns its shot")
        voice[sample(t) : sample(t) + len(y)] = y
        scenes.append(dict(id=line["id"], part=line["part"], start=start, bars=n, length=dur))
        lines.append(dict(scene=line["id"], start=t, end=end, speed=line["data"][1], text=line["text"]))
        cursor += n
    timing = dict(
        bpm=112,
        bar=bar,
        beat=beat,
        voice="af_heart · Hugging Face",
        music="Port of Spain Carnival Flow",
        duration=duration,
        parts=spec["parts"],
        scenes=scenes,
        lines=lines,
    )
    (root / "timing.js").write_text(
        "window.FILM_TIMING = " + json.dumps(timing, ensure_ascii=False, indent=2) + ";\n"
    )
    sf.write(cache / "voice.wav", voice, rate, subtype="PCM_24")
    subprocess.run(
        [
            "ffmpeg",
            "-v",
            "error",
            "-y",
            "-i",
            str(cache / "voice.wav"),
            "-c:a",
            "libmp3lame",
            "-b:a",
            "160k",
            "-metadata",
            "title=The handoff · Narration",
            str(root / (root.name + ".mp3")),
        ],
        check=True,
    )
    return voice, timing


def music(path, timing):
    if (
        hashlib.sha256(path.read_bytes()).hexdigest()
        != "ef16130e5db7ce0f95be0c4a01788436154a216eeb90db0d30899bd98e4c501c"
    ):
        raise ValueError("Use the credited Pixabay download 330709")
    song = signal.resample_poly(sf.read(path, dtype="float32")[0], 160, 147, axis=0)
    bed = np.zeros((count, 2), dtype="f")
    at = 0
    # Work in four-bar phrases. Reserve the band's final cadence for the ident.
    for begin, end in [(0, 32), (12, 24), (0, 12), (16, 28), (24, 40)]:
        i = sample(at * bar)
        j = sample(begin * bar)
        length = min(sample((at + end - begin) * bar) - i, len(song) - j)
        blend = min(j, sample(0.024)) if i else 0
        if blend:
            weight = np.linspace(0, 1, blend)[:, None]
            bed[i - blend : i] += weight * (song[j - blend : j] - bed[i - blend : i])
        elif i:
            bed[i - sample(0.012) : i] *= np.linspace(1, 0, sample(0.012))[:, None]
        bed[i : i + length] = song[j : j + length]
        at += end - begin
    assert at == sum(bars)
    bed = filt(bed, 32, "highpass")
    bed -= 0.23 * filt(bed, [900, 4050], "bandpass")
    # Give the quieter steel pan break the same headroom beneath the voice.
    rms = np.sqrt(np.maximum(0.0001, ndimage.uniform_filter1d(bed.mean(axis=1) ** 2, sample(2 * bar))))
    bed *= np.clip((0.13 / rms) ** 0.51, 0.75, 1.62)[:, None]
    bed = level(bed, -17.5)
    env = np.ones(count, dtype="f")
    for line in timing["lines"]:
        a, b = sample(line["start"]), sample(line["end"])
        i = max(0, a - sample(0.34))
        j = min(count, b + sample(0.58))
        env[i:a] = np.minimum(env[i:a], np.linspace(1, 0, a - i) ** 1.7)
        env[a:b] = 0
        env[b:j] = np.minimum(env[b:j], np.linspace(0, 1, j - b) ** 1.45)
    bed *= (amp(-10.6) + env * (amp(-1) - amp(-10.6)))[:, None]
    return ramp(bed, 0.017, 0.14)


def sound(stage, t, style, pan=0):
    sweep = style in ("swipe", "whip")
    n = sample(0.91 if sweep else 0.46)
    x = np.arange(n) / rate
    noise = rng.normal(size=n)
    if sweep:
        x = x - 0.384
        centre = -0.018
        env = np.exp(-(((x - centre) / np.where(x < centre, 0.13, 0.187)) ** 2))
        low = filt(noise, [126, 970], "bandpass")
        hi = filt(noise, [2500, 8200], "bandpass")
        y = (low + 0.135 * hi) * env
        y += 0.291 * np.sin(2 * math.pi * (100 * x - 128 * x * x)) * np.exp(-(((x - 0.034) / 0.081) ** 2))
        pan = np.tanh(x * 8) * (0.68 if pan >= 0 else -0.68)
        i = sample(t - 0.384)
        db = -15 if style == "swipe" else -20
    else:
        i = sample(t)
        freq, db = {"click": (1270, -24), "beat": (179, -15), "tick": (2557, -23), "bell": (880, -20)}[
            style
        ]
        ring = {"click": 0.011, "beat": 0.065, "tick": 0.025, "bell": 0.138}[style]
        y = (np.sin(TAU * freq * x) + 0.29 * np.sin(TAU * freq * 2.037 * x)) * np.exp(-x / ring)
        y += 0.49 * filt(noise, [482, 4477], "bandpass") * np.exp(-x / 0.009)
        if style == "beat":
            y += np.sin(TAU * (76 * x - 38 * x * x)) * np.exp(-x / 0.119)
    y = ramp(y, 0.00072, 0.007) * amp(db) / max(abs(y))
    stage[i : i + n] += np.column_stack((y * np.sqrt((1 - pan) * 0.5), y * np.sqrt((1 + pan) * 0.5)))


TAU = 2 * math.pi


def master(voice, timing, path):
    audio = music(path, timing)
    audio += voice[:, None]
    for t, style in [
        (0.045, "beat"),
        (0.537, "tick"),
        (1.07, "tick"),
        (2.143, "tick"),
        (6 * beat, "swipe"),
        (16 * beat, "beat"),
        (20 * beat, "swipe"),
        (28 * beat, "whip"),
        (29 * beat, "tick"),
        (30 * beat, "tick"),
        (31 * beat, "tick"),
    ]:
        sound(audio, t, style)
    for shot in timing["scenes"]:
        if shot["id"] in cuts:
            sound(audio, shot["start"], "swipe", -1 if shot["id"] == "climb" else 1)
    # Gesture cues are measured from the same edit as the pointer.
    events = subprocess.check_output(
        [
            "node",
            "--input-type=module",
            "-e",
            "import {sounds} from './edit.js'; console.log(JSON.stringify(sounds()))",
        ],
        cwd=root,
    )
    for t, style, pan in json.loads(events):
        sound(audio, t, style, pan)
    audio = level(audio, -16)
    peak = ndimage.maximum_filter1d(abs(audio).max(axis=1), sample(0.043))
    limiter = np.minimum(1, amp(-1.8) / np.maximum(peak, 0.0001))
    audio *= ndimage.uniform_filter1d(limiter, sample(0.031))[:, None]
    print(
        f"Master {duration:.2f} s, {meter.integrated_loudness(audio):.2f} LUFS, {20*math.log10(np.max(abs(audio))):.2f} dBFS"
    )
    sf.write(cache / "master.wav", audio, rate, subtype="PCM_24")


if __name__ == "__main__":
    arg = argparse.ArgumentParser()
    arg.add_argument("--music", required=True, type=Path)
    opt = arg.parse_args()
    master(*voiceover(), opt.music)
