"""Measure every take in a folder, because Claude cannot hear: start delay, length, peak, loudness, brightness and
tail, checked against the plan's targets per cue. Writes measure.json (shown on the listening page) and prints a
table with the problems.

usage: python measure_takes.py <folder> [--plan plan.json]
  Takes are matched to cues by file name: <cue id>_<n>.ogg (as audio_prep.py names them).
  Flags: LATE START (sound begins > 15 ms in), LENGTH outside the category range, PEAK more than 2 dB off the
  target, CLIP (peak >= -0.3 dBFS), LONG TAIL (> 40 % of the length below -30 dB of the peak), OFF-FAMILY
  (brightness more than 1.8x / under 0.55x the median of the other takes of the same category, when there are at
  least 3: that take will not match its siblings, e.g. one hit much thinner than the other hits).
Needs ffmpeg and numpy.
"""
import argparse
import json
import os
import re
import subprocess
import sys

import numpy as np

EXT = (".ogg", ".wav", ".mp3", ".flac", ".opus")
SR = 48000


def decode(path):
    r = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                       capture_output=True)
    if r.returncode:
        raise RuntimeError(r.stderr.decode("utf-8", "replace"))
    return np.frombuffer(r.stdout, dtype=np.float32)


def db(x):
    return 20 * np.log10(max(float(x), 1e-9))


def measure(a):
    if len(a) == 0:
        return None
    peak = float(np.abs(a).max())
    above = np.nonzero(np.abs(a) > peak * 10 ** (-40 / 20))[0]
    onset = above[0] / SR if len(above) else 0.0
    end = above[-1] / SR if len(above) else 0.0
    # tail: share of the sounding part that is more than 30 dB under the peak (RMS in 10 ms windows)
    w = int(0.01 * SR)
    seg = a[above[0]:above[-1] + 1] if len(above) else a
    n = max(1, len(seg) // w)
    rms = np.sqrt((seg[: n * w].reshape(n, w) ** 2).mean(1)) if len(seg) >= w else np.array([np.sqrt((seg ** 2).mean())])
    tail = float((rms < peak * 10 ** (-30 / 20)).mean())
    # brightness: spectral centroid of the loudest 200 ms
    i = int(np.argmax(np.abs(a)))
    win = a[max(0, i - int(0.05 * SR)): i + int(0.15 * SR)]
    spec = np.abs(np.fft.rfft(win * np.hanning(len(win)))) ** 2 if len(win) > 32 else np.zeros(2)  # power, not magnitude
    freqs = np.fft.rfftfreq(len(win), 1 / SR) if len(win) > 32 else np.zeros(2)
    centroid = float((spec * freqs).sum() / spec.sum()) if spec.sum() > 0 else 0.0
    return {"length": round(len(a) / SR, 3), "onset_ms": round(onset * 1000, 1), "sound_end": round(end, 3),
            "peak_db": round(db(peak), 1), "rms_db": round(db(np.sqrt((a ** 2).mean())), 1),
            "tail_share": round(tail, 2), "brightness_hz": round(centroid)}


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("folder"); ap.add_argument("--plan")
    a = ap.parse_args()
    plan = {}
    if a.plan:
        plan = {c["id"]: c for c in json.load(open(a.plan, encoding="utf-8"))["cues"]}
    files = sorted(f for f in os.listdir(a.folder) if f.lower().endswith(EXT))
    if not files:
        sys.exit("no audio files in " + a.folder)
    res = {}
    for f in files:
        m = measure(decode(os.path.join(a.folder, f)))
        if m is None:
            res[f] = {"flags": ["EMPTY"]}
            continue
        cue = re.sub(r"[_-]?\d+$", "", os.path.splitext(f)[0])
        m["cue"] = cue
        res[f] = m
    def group(m):
        p = plan.get(m.get("cue"))
        return p["category"] if p else m.get("cue")
    by_group = {}
    for m in res.values():
        if m.get("brightness_hz"):
            by_group.setdefault(group(m), []).append(m["brightness_hz"])
    for f, m in res.items():
        if "flags" in m:
            continue
        fl, p = [], plan.get(m["cue"])
        if m["onset_ms"] > 15:
            fl.append(f"LATE START {m['onset_ms']:.0f} ms")
        if m["peak_db"] >= -0.3:
            fl.append("CLIP")
        if p and p.get("category") != "ambience":
            lo, hi = p["dur_range"]
            if not lo <= m["length"] <= hi:
                fl.append(f"LENGTH {m['length']:.2f}s not in {lo}-{hi}s")
            if p.get("peak_db") is not None and abs(m["peak_db"] - p["peak_db"]) > 2:
                fl.append(f"PEAK {m['peak_db']} dB, target {p['peak_db']} (set the gain in audio_prep --peak)")
            if m["tail_share"] > 0.4:
                fl.append(f"LONG TAIL {int(m['tail_share'] * 100)}%")
        sib = by_group.get(group(m), [])
        med = float(np.median(sib)) if sib else 0
        if len(sib) >= 3 and group(m) != "ambience" and m["brightness_hz"] and not 0.55 * med <= m["brightness_hz"] <= 1.8 * med:
            fl.append(f"OFF-FAMILY brightness {m['brightness_hz']} Hz vs {med:.0f} Hz for the other {group(m)} takes")
        m["flags"] = fl
    json.dump(res, open(os.path.join(a.folder, "measure.json"), "w", encoding="utf-8"), indent=1)
    print(f"{'take':28} {'len':>6} {'start':>7} {'peak':>6} {'bright':>7}  flags")
    for f, m in res.items():
        if "length" not in m:
            print(f"{f:28} {'':>6} {'':>7} {'':>6} {'':>7}  {', '.join(m['flags'])}")
            continue
        print(f"{f:28} {m['length']:6.2f} {m['onset_ms']:5.0f}ms {m['peak_db']:6.1f} {m['brightness_hz']:7d}  "
              f"{', '.join(m['flags']) or 'ok'}")
    print(f"-> {os.path.join(a.folder, 'measure.json')}")


if __name__ == "__main__":
    main()
