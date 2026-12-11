---
name: transition-smoothness
description: Check (and fix) that every transition, VFX and UI change in a game or app is eased instead of instant - nothing pops in, vanishes, snaps or hard-cuts. Works for any engine (Cocos Creator 2.x/3.x, Unity, Godot, Phaser, PixiJS, Three.js, plain web/DOM): a static audit of the code for instant changes, a review of each against the rules below, and a runtime check that plays the build frame by frame and flags one-frame jumps with screenshots. Use when the user says "check the transitions", "make it smooth", "nothing should appear instantly", "VFX looks abrupt / pops", "polish pass", "tween check", "fade it in/out", before shipping a playable ad or a UI change, or after building any feature that shows, hides, swaps or moves things.
---

# Transition smoothness check

Goal: no visible change happens in a single frame unless it is a deliberate impact (and even then
it has a follow-through). Players read instant changes as bugs or cheapness. This skill finds them in
the code, judges each one, fixes them, and proves the result on the running build.

## 0. Know the engine

Look at the project files: `assets/*.ts` + `settings/` (Cocos Creator 3.x; 2.x has `cc.Class` and
`cc.tween`), `*.cs` + `ProjectSettings/` (Unity: DOTween? LeanTween? Animator? coroutines?),
`project.godot` (Godot: `Tween`, `AnimationPlayer`), `package.json` with phaser / pixi.js / three /
gsap, or plain HTML/CSS. Read `references/engines.md` for that engine's instant-change patterns, its
tween API and how to run it in a browser. Use the project's own tween helper if it has one (match its
style); never add a tween library for this.

## 1. Static audit: list every instant change

Grep the game code (not engine / vendor / generated code) with the engine's patterns from
`references/engines.md`. Each hit is a candidate: something shown, hidden, created, destroyed,
re-parented, re-textured, re-coloured, re-texted or moved without an interpolation. Also read the code
that runs on: level / scene / state changes, wins / losses / end screens, popups and toasts, score and
counter updates, tutorial hands and hints, button presses, spawning and despawning, camera moves.

Make a table: `file:line | what changes | when | instant? | verdict`.

## 2. Judge each candidate

Instant is FINE when the player cannot see it happen:
- initial setup before the first frame is shown (or while the screen / ad is not visible yet);
- under a full-screen cover that is itself faded (the change happens while covered);
- off screen, at zero opacity / zero scale, or behind something opaque;
- the END of a tween (e.g. `active = false` / `destroy()` in the tween's completion callback after the
  fade reached 0; snapping to the exact final value after an eased approach);
- per-frame continuous updates (driving, following, physics) that move a little every frame;
- a deliberate hit (impact flash, screen shake start) that is followed by an eased recovery.

Instant is a BUG when the player sees it: appear / disappear, text or number swap, sprite / colour
swap, position or scale snap, scene or panel cut, audio starting or stopping at full volume (music
especially), a particle effect switched off with its particles deleted mid-air, a tween killed and the
object left mid-way or jumped to its end, a new popup destroying the old one in the same frame.

Also flag these smoothness bugs even though something is tweened:
- `linear` easing on UI motion or scale (use sine / quad / cubic in-out; backOut for pops);
- durations out of range (table below), or so many simultaneous tweens that the eye cannot follow;
- tweens on the same property fighting (no stop / kill of the previous tween before a new one);
- a tween that depends on a node that may be destroyed or deactivated mid-way (Cocos 3.8 does not run
  tweens of inactive nodes; Unity coroutines stop when the GameObject deactivates);
- motion that starts or stops at full speed (no ease-in / ease-out, no brake at the end of a drive);
- loops that restart with a jump (pulse 1 -> 1.1 -> snap back to 1 instead of easing back).

## 3. Fix

Durations and easings that read well (seconds):

| Change | Duration | Easing |
|---|---|---|
| Micro feedback (button press dip, tap squash) | 0.06-0.12 | quadOut, back with backOut |
| Fade in / out of HUD bits, hints, hands | 0.2-0.35 | sineOut in, quadIn / sineIn out |
| Popup / word / badge appear | 0.25-0.45 | backOut to ~1.1, then sineOut to 1 |
| Popup leave | 0.15-0.3 | quadIn (+ slight scale up or down) |
| Swap of content in place (text, icon, colour, frame) | 0.2-0.4 | cross-fade, or out (quadIn) then in (backOut) |
| Object moves across the screen | 0.3-0.8 | sine / cubic in-out, brake near the target |
| Level / board / scene change, camera pan | 0.6-1.0 | cubicInOut (or quart for long pans) |
| Full-screen cover (end card, overlay) | 0.3-0.5 | sineOut fade + slight scale |
| Music start / stop, ducking | 0.3-1.0 | linear volume ramp is fine for audio |
| Blink / pulse / breathing loops | period 0.6-1.8 | sineInOut both ways, or opacity from a sine |

Rules when fixing:
- Show = make visible at opacity 0 / small scale, then tween in. Hide = tween out, THEN deactivate /
  destroy in the completion callback.
- Replace = the old one tweens out while the new one tweens in (overlap ~0.1 s), never destroy-then-create.
- Stop the previous tween on the same target before starting a new one; on interruption, tween from
  the CURRENT value, do not jump to a preset start.
- Particles: stop emission and let live particles finish (`stopSystem()` / `Stop(true,
  StopEmitting)` / `emitting = false`), destroy the emitter afterwards.
- Keep game-rule timing separate from visual timing: logic may change instantly (a cell is free, a
  counter increments) as long as what is drawn eases.
- Respect the project's rules (e.g. playable ads: every clock must run on the engine's director so it
  pauses when the ad is hidden; never open a store from a tween callback).

## 4. Prove it at runtime

Static reading misses things (engine defaults, prefab animations, CSS). Play the build and look at it
frame by frame.

**Web builds (any engine with an HTML build, or a web page)**:

```
node <skill>/scripts/frame-jumps.mjs --html build/index.html --size 390x844 --seconds 10 \
     --steps steps.json --out frame-jumps-out [--keep-frames]
```

It runs the page in headless Chrome in slow motion (all page clocks slowed `--slowmo` times, so each
screenshot is a frame or so of game time apart), applies the taps / keys / evals in `steps.json` at
their game times, and reports every block of the screen that changed completely in one frame while it
was still just before and after, and could not be explained by something moving nearby. Each finding
has an evidence PNG (frame before | frame after, red boxes) in `--out`. Exit code 3 = findings.

Write `steps.json` to walk through the transitions under test (start, a tap, a win, a level change,
the end screen): `[{ "at": 1500, "tap": [0.5, 0.62] }, { "at": 4000, "eval": "..." }]` (tap = viewport
fractions). Find tap points from a screenshot or from the engine's scene graph (Cocos: `cc.director
.getScene()`; Unity WebGL: send a message to the game). Open every evidence PNG and decide: real pop ->
fix; motion or a deliberate hit -> note it. Re-run until clean.

**Native / editor-only projects (Unity editor, native Cocos, Godot desktop)**: record frames (Unity
Recorder "Image Sequence" at 30 fps, Godot `--write-movie frames/f.png`, a screen recording turned
into PNGs) and run `frame-jumps.mjs --frames <dir> --fps 30`. Or make a WebGL / web export and use
`--html`.

Tuning: `--high` (change that counts as a jump, default 38/255), `--low` (stillness, 7),
`--min-blocks` (ignore smaller clusters, 3), `--block` (12 px), `--search` (48 px motion search).
Snow, sparkles and other particles are small and keep moving, so they do not trip it; a big blinking
element with a hard on/off WILL (that is a finding: blink with an eased opacity).

## 5. Report

Give the user: what was instant and is now eased (file:line, old -> new), what stays instant on
purpose and why, the runtime check result (frames, findings, evidence paths), and anything you could
not check (e.g. no web build). Keep the project's conventions (comments, names) in the fixes.
