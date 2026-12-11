"""Plan a game's sound pass before spending credits: turn a cue list into one ElevenLabs prompt per cue, with the
category's target length, level and timing, the number of takes, and a credit estimate.

usage: python sfx_plan.py <cues.json> <out dir> [--palette "cartoony, bright, clean"] [--credits-per-take 17]
  cues.json  [{"id": "hit", "type": "hit", "desc": "a hammer hits a ceramic piggy bank that does not break",
               "material": "glazed ceramic, coins inside", "often": true, "dur": 0.4}, ...]
             type: one of the keys of CATEGORIES below; dur (optional) overrides the category's default length.
  --palette  the game's sound family, added to every prompt so all sounds belong together.
Writes <out>/plan.json (read by measure_takes.py) and <out>/plan.md (the table to show the user for approval).
Nothing is generated here: Claude sends each prompt with the ElevenLabs MCP after the user approves the plan.
"""
import argparse
import json
import os
import sys

# type: (category, default seconds, (min, max) seconds, target peak dBFS, timing note, prompt shape)
CATEGORIES = {
    "hit":      ("impact",   0.35, (0.12, 0.6),  -3,  "on the hit frame",
                 "short punchy impact, the hit at the very start, quick natural decay"),
    "break":    ("break",    0.8,  (0.35, 1.4),  -3,  "on the hit frame; replaces the hit sound, never both",
                 "crunchy break with small debris, the impact at the very start"),
    "pickup":   ("pickup",   0.35, (0.12, 0.7),  -6,  "when the item reaches the counter / is collected",
                 "bright rewarding pickup, starts immediately"),
    "success":  ("ding",     1.0,  (0.5, 1.6),   -5,  "on the result",
                 "cheerful short success sting, starts immediately"),
    "fail":     ("fail",     1.0,  (0.5, 1.6),   -6,  "on the result",
                 "playful short fail sound, not scary, starts immediately"),
    "ui_tap":   ("click",    0.08, (0.03, 0.15), -12, "on press",
                 "soft dry UI tap, very short"),
    "appear":   ("pop",      0.2,  (0.08, 0.4),  -8,  "on the frame the thing appears",
                 "light pop, starts immediately"),
    "movement": ("whoosh",   0.35, (0.15, 0.7),  -9,  "starts 2 frames (~33 ms) before the move; length = the move",
                 "airy whoosh that follows the motion, no impact at the end unless asked"),
    "tick":     ("tick",     0.08, (0.03, 0.15), -14, "on the tick",
                 "single tiny tick, one hit only"),
    "build_up": ("riser",    1.5,  (0.6, 3.5),   -6,  "ENDS on the hit: start it at hit time minus its length",
                 "rising build-up that swells to a peak at the very end, no hit at the end"),
    "ambience": ("ambience", 15.0, (8.0, 30.0),  None, "loops under everything, quiet (about -35 LUFS)",
                 "seamless steady background ambience, no sudden events"),
}
TAIL = "no music, no voice, no reverb"


def prompt_for(c, palette):
    cat, d0, _, _, _, shape = CATEGORIES[c["type"]]
    dur = float(c.get("dur", d0))
    parts = [f"Casual mobile game, {palette}" if palette else "Casual mobile game",
             c["desc"].rstrip(".")]
    if c.get("material"):
        parts.append(f"only {c['material']} sounds")
    if c.get("avoid"):
        parts.append("no " + ", no ".join(c["avoid"]))
    parts.append(shape)
    parts.append(f"about {dur:g} seconds" if cat != "ambience" else f"about {dur:g} seconds, loopable")
    parts.append(TAIL if cat != "ambience" else "no music, no voice")
    rest = ", ".join(parts[2:])
    return ": ".join(parts[:2]) + ". " + rest[:1].upper() + rest[1:] + "."


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("cues"); ap.add_argument("out"); ap.add_argument("--palette", default="")
    ap.add_argument("--credits-per-take", type=float, default=17)
    a = ap.parse_args()
    cues = json.load(open(a.cues, encoding="utf-8"))
    bad = [c.get("id", "?") for c in cues if c.get("type") not in CATEGORIES]
    if bad:
        sys.exit(f"unknown type for {bad}; use one of: {', '.join(CATEGORIES)}")
    ids = [c["id"] for c in cues]
    if len(ids) != len(set(ids)):
        sys.exit("cue ids must be unique")
    plan, total = [], 0
    for c in cues:
        cat, d0, rng, peak, timing, _ = CATEGORIES[c["type"]]
        takes = 4 if c.get("often") else 3
        total += takes
        plan.append({"id": c["id"], "type": c["type"], "category": cat, "dur": float(c.get("dur", d0)),
                     "dur_range": rng, "peak_db": peak, "timing": timing, "takes": takes,
                     "keep": "2-3 takes, play one at random with +-5% pitch" if c.get("often") else "1 take",
                     "prompt": prompt_for(c, a.palette),
                     "elevenlabs": {"node_type": "sfx", "model_id": "eleven_text_to_sound_v3",
                                    "generations_count": takes}})
    os.makedirs(a.out, exist_ok=True)
    json.dump({"palette": a.palette, "cues": plan}, open(os.path.join(a.out, "plan.json"), "w", encoding="utf-8"),
              indent=1, ensure_ascii=False)
    rows = ["| Cue | Category | Length | Peak | Timing | Takes / keep | Prompt |", "|---|---|---|---|---|---|---|"]
    for p in plan:
        pk = f"{p['peak_db']} dBFS" if p["peak_db"] is not None else "-35 LUFS"
        rows.append(f"| {p['id']} | {p['category']} | {p['dur']:g} s | {pk} | {p['timing']} | {p['takes']} / {p['keep']} | {p['prompt']} |")
    est = total * a.credits_per_take
    rows += ["", f"Total: {total} takes, about {est:.0f} credits (estimate: {a.credits_per_take:g} per take; check with "
             "estimate_only on the first call)."]
    open(os.path.join(a.out, "plan.md"), "w", encoding="utf-8").write("\n".join(rows) + "\n")
    print("\n".join(rows))


if __name__ == "__main__":
    main()
