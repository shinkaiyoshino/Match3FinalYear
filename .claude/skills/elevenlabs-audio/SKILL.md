---
name: elevenlabs-audio
description: Use when a Gen Studio / Horizon game needs sound effects, background music or a voice line made with ElevenLabs (the ElevenLabs MCP connector, creative_* tools) - planning a sound pass from the game's events (cue list, categories, levels, timing), writing SFX and music prompts, estimating and spending credits, polling runs, downloading takes, trimming / normalising / converting them to OGG, building a listening page so the user picks takes, then naming and wiring them; measuring every take since Claude cannot hear. Triggers - "gen âm thanh", "sound pass", "âm thanh cho cả game", "gen nhạc", "elevenlabs", "eleven labs", "sound effect", "nhạc nền", "tiếng đập", "SFX".
---

# Sound effects and music with ElevenLabs

Scripts: `scripts/sfx_plan.py` (cue list -> one prompt per cue + levels + credit estimate), `scripts/audio_prep.py`
(download / trim / normalise / OGG), `scripts/measure_takes.py` (numbers and flags per take),
`scripts/listen_page.py` (listening page with the numbers).
Needs ffmpeg + ffprobe on PATH. General audio rules (formats, wiring, one sound per moment): reference
`horizon-studio-direct/references/audio.md`; Sound component details: skill `meta-audio`.

## How a sound pass goes (read `references/sound-pass.md` for the details)

Claude cannot hear, so nothing is judged by feel: every step is measured and the user's ears make the picks.

```
cues.json (every game moment that needs a sound: hit, break, pickup, ui_tap, movement, build_up, ambience...)
 -> sfx_plan.py      plan.md: category, length, peak, timing, takes, exact prompt, credits  -> user approves
 -> ElevenLabs MCP   one call per cue (3 takes, 4 for sounds that fire often), one flow
 -> audio_prep.py    --plan: trim, per-category peak (hit -3, UI -12, tick -14 dBFS, ambience -35 LUFS), OGG
 -> measure_takes.py LATE START / LENGTH / PEAK / CLIP / LONG TAIL / OFF-FAMILY per take
 -> listen_page.py   the user plays, repeats x6, picks (2-3 variants for frequent sounds)
 -> wire + SOUND.md + 5 things for the user to check with headphones and a phone speaker
```

For one or two sounds the same steps apply without `cues.json`: write the prompt by the recipe below.

## Setup (once per machine)

```bash
claude mcp add --scope user --transport http elevenlabs https://api.elevenlabs.io/v1/mcp
```
The user signs in through `/mcp` the first time. Check the connection and credits with `account_get_usage`.

## Rules

- **Every generation spends the user's credits.** Before a batch, say how many sounds x how many takes and the cost
  (an SFX take was about 17 credits; `estimate_only: true` on the first call returns the price without generating).
  Music costs much more: ask first.
- **One call per request. Never re-send a generation to "retry"**: it starts and bills a second run. If a run is
  slow, keep polling.
- Keep all takes of a project on **one flow** (`creative_create_flow` once, then pass its `flow_id`), so the user can
  open the flow page and everything stays together. Label old nodes or delete rejected ones
  (`creative_update_flow_nodes`, `creative_delete_flow_nodes`) so the flow does not become a mess.
- Studio never gets MP3 (it crashes Android). ElevenLabs returns MP3: always run `audio_prep.py`.
- The user picks by ear. Never wire a sound the user has not heard on the listening page.

## Sound effects

Tool: `creative_generate_in_flow` with `node_type: "sfx"`, `model_id: "eleven_text_to_sound_v3"`,
`generations_count: 3` (3-4 takes per sound is the sweet spot), `flow_id`.

Prompt recipe (what worked):
1. Context: "Casual mobile game:" / "Casual mobile game UI:".
2. The event in concrete physical terms: what object, what material, what happens
   ("a glazed ceramic clay piggy bank is struck hard and shatters: bright ceramic clink, crunchy pottery crack,
   clay shards and coins tinkle and scatter on a table").
3. Exclusions for what the model likes to add: "Only ceramic, clay and coin sounds, no wood", "no glass ring",
   "no wind noise".
4. Shape and length: "one-shot", "about 0.4 seconds", "impact at the very start" / "starts immediately",
   "one hit only".
5. Always end with "no music, no voice, no reverb" (unless the sound needs a room).

Examples that were kept: a hollow ceramic "tonk" with coins rattling (hit), a stamp thump + cash-register
ka-ching (pay a bill), "soft magical swish with tiny twinkling sparkles, rising pitch, 0.5 s" (card flies in),
"short sad cartoon bwomp + two-note trombone wah-wah, playful, under 1.5 s" (fail), "single cartoon wooden tock,
0.1 s, one hit only" (countdown).

To match the original game's sound, describe the original take in the prompt (material, pitch, length) after
listening to it on the page next to the new takes; do not upload copyrighted audio as a model input unless the user
owns it.

## Music

1. `creative_get_model_guide` for `eleven_music_v2_5` before the first prompt.
2. `creative_create_flow` named after the game, then `creative_generate_in_flow` (or `creative_add_flow_node` +
   `creative_run_flow_nodes`) with `node_type: "music"`, `model_id: "eleven_music_v2_5"`,
   `model_parameters: {instrumental: true, lyrics_type: "instrumental", duration_seconds: 90-120}`.
3. Prompt: mood, instruments, key and BPM, energy curve, and "steady energy with no big build so it loops"
   for menu / gameplay loops. Separate tracks for Home and for the run.
4. **Matching a reference track the user owns**: upload it (`creative_create_asset_upload` -> PUT the bytes ->
   `creative_finalize_asset_upload` with the `flow_id`), add an `llm` node connected to the uploads that describes
   each track precisely (key, BPM, instruments, groove, mix), then feed that description into the music node's
   prompt. This got much closer than describing the reference from memory.
5. Loops: pick takes whose ending flows into the start; `audio_prep.py --mode music` fades the last 1.5 s. If a
   seamless loop is needed, cut at a bar line in an editor and check it on the listening page with Repeat.

## Polling and download

- Generation tools return at once with `session_ids`. Poll `creative_get_flow_run_status` (flow_id + session_ids)
  every `poll_after_seconds` until `all_completed` or `has_failures`. Report failures; do not regenerate silently.
- Each finished take has a `content_url` (a signed MP3 URL that **expires after a few hours**): process them right
  away.

```bash
python scripts/audio_prep.py Downloads/<feature>_audio hit_1="<content_url>" hit_2="<content_url>" hit_3="<content_url>"
python scripts/audio_prep.py Downloads/<feature>_audio --mode music home_1="<content_url>"
python scripts/listen_page.py Downloads/<feature>_audio --title "Hit sounds" --note "Pick one per group"
```
SFX mode trims silence at both ends (the sound must start on the game frame it is triggered), fades the last 20 ms,
makes it mono 48 kHz and sets the peak to -3 dBFS. Music mode keeps stereo and sets loudness to -16 LUFS.

## Listening page and the user's pick

Open `index.html` from the folder. The user plays each take, uses **Repeat x6** for sounds that fire often (hits,
coins), and presses **Pick**; the picks line at the top is copied back into the chat. Put the game's current sound
(if any) in the same folder as `current_1.ogg` so old and new are compared side by side. When two sounds can play
together in the game (swing then hit, hit then break), make a page button that plays them with the game's real
timing, because the overlap is what the player hears.

## Into the game

- Rename the kept takes per convention: `Assets/<Feature>/Sfx/sfx-<feature>_<event>.ogg`,
  `Assets/Audio/Music/music_<screen>.ogg`; lowercase, no spaces.
- Push them through git (they reach Studio after Pull); wire the Sound component and the play call in code yourself
  (see `horizon-studio-direct`). Wiring rules: one gameplay moment = one sound; limit rapid repeats; vary pitch
  instead of adding more files.
- Test row for the user: "the sound plays on the hit frame, not late; no double sound when a target breaks".

## Lessons

- A smash that broke a target played hit + break together and sounded wrong: one moment, one sound, chosen by priority.
- `afade=t=out:st=0` in an ffmpeg chain silences everything after the fade; fade the tail by fading in the reversed
  head (what `audio_prep.py` does) or compute `st` from the duration.
- Takes often start with 50-300 ms of silence or end with a long tail; untrimmed, the sound plays late in game.
- Generated takes vary a lot: 3 takes per sound beat 1 take + re-prompting, credit for credit.
