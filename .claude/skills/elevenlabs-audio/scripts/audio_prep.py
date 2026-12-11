"""Turn generated audio (ElevenLabs / Suno MP3s, or any file) into game-ready OGG files for Gen Studio.

usage: python audio_prep.py <out dir> <name=src> [<name=src> ...] [--mode sfx|music] [--peak -3] [--lufs -16] [--plan plan.json]
  src    a local file, or an http(s) URL (ElevenLabs content_url; signed URLs expire after a few hours,
         so download soon after the run finishes)
  --mode sfx    (default) trim silence at both ends (the impact must be at the very start), 20 ms fade out,
                mono 48 kHz, peak normalised to --peak dBFS
  --mode music  keep the start, loudness normalised to --lufs LUFS (stereo kept), 1.5 s fade out
  --plan        plan.json from sfx_plan.py: each take (<cue id>_<n>) gets its category's peak (a UI click much
                quieter than a hit); ambience cues are loudness-normalised to -35 LUFS and keep their start.
Writes <out dir>/<name>.ogg (Vorbis q6) and prints duration, peak and the gain it applied.
Studio takes WAV / OGG / OPUS / FLAC, never MP3. Needs ffmpeg + ffprobe on PATH.
"""
import argparse
import json
import os
import re
import subprocess
import sys
import tempfile
import urllib.request


def run(args):
    return subprocess.run(args, capture_output=True, text=True, encoding="utf-8", errors="replace")


def duration(path):
    r = run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path])
    try:
        return float(r.stdout.strip())
    except ValueError:
        return 0.0


def peak_db(path):
    r = run(["ffmpeg", "-hide_banner", "-i", path, "-af", "volumedetect", "-f", "null", "-"])
    m = re.search(r"max_volume: (-?[0-9.]+) dB", r.stderr)
    return float(m.group(1)) if m else None


def fetch(src, tmp):
    if not re.match(r"https?://", src):
        if not os.path.exists(src):
            sys.exit(f"missing file: {src}")
        return src
    dst = os.path.join(tmp, "dl_" + str(abs(hash(src))) + ".bin")
    with urllib.request.urlopen(src, timeout=60) as r, open(dst, "wb") as f:
        f.write(r.read())
    return dst


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("out"); ap.add_argument("items", nargs="+")
    ap.add_argument("--mode", choices=["sfx", "music"], default="sfx")
    ap.add_argument("--peak", type=float, default=-3.0); ap.add_argument("--lufs", type=float, default=-16.0)
    ap.add_argument("--plan")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    plan = {c["id"]: c for c in json.load(open(a.plan, encoding="utf-8"))["cues"]} if a.plan else {}
    with tempfile.TemporaryDirectory() as tmp:
        for item in a.items:
            if "=" not in item:
                sys.exit(f"expected name=src, got {item}")
            name, src = item.split("=", 1)
            path = fetch(src, tmp)
            mid = os.path.join(tmp, name + ".wav")
            out = os.path.join(a.out, name + ".ogg")
            cue = plan.get(re.sub(r"[_-]?\d+$", "", name))
            mode, peak_target, lufs = a.mode, a.peak, a.lufs
            if cue:
                if cue["category"] == "ambience":
                    mode, lufs = "music", -35.0
                elif cue.get("peak_db") is not None:
                    peak_target = float(cue["peak_db"])
            if mode == "sfx":
                # Trim the head, reverse, trim the tail, fade IN the reversed head (= a 20 ms fade out at the
                # real end), reverse back. Note: afade=t=out:st=0 would silence everything after 20 ms.
                trim = ("silenceremove=start_periods=1:start_threshold=-62dB,areverse,"
                        "silenceremove=start_periods=1:start_threshold=-62dB,afade=t=in:d=0.02,areverse")
                r = run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", path, "-af", trim, "-ac", "1", "-ar", "48000", mid])
                if r.returncode:
                    sys.exit(r.stderr)
                pk = peak_db(mid)
                if pk is None:
                    sys.exit(f"{name}: silent after trimming (is the source empty?)")
                gain = peak_target - pk
                r = run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", mid, "-af", f"volume={gain:.2f}dB",
                         "-c:a", "libvorbis", "-q:a", "6", out])
            else:
                d = duration(path)
                fade = f",afade=t=out:st={max(0.0, d - 1.5):.2f}:d=1.5" if d > 3 else ""
                pk, gain = peak_db(path), None
                r = run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", path, "-af",
                         f"loudnorm=I={lufs}:TP=-1.5:LRA=11{fade}", "-ar", "48000", "-c:a", "libvorbis", "-q:a", "6", out])
            if r.returncode:
                sys.exit(r.stderr)
            g = f"gain {gain:+.1f} dB" if gain is not None else f"loudnorm {lufs} LUFS"
            print(f"{name}.ogg  {duration(out):.2f} s  source peak {pk} dB  {g}")


if __name__ == "__main__":
    main()
