# Sound pass for a game: plan, generate, measure, prove

Adapted for games and ElevenLabs from the `sound-effects` skill in Barty-Bart/motion-graphics
(https://github.com/Barty-Bart/motion-graphics/tree/main/skills/sound-effects), which is built on Vox's sound-pass
prompt (@Voxyz_ai). Keep that credit. That skill places library sounds on a video timeline; here the sounds are
generated with ElevenLabs and played by game events.

**Claude cannot hear.** Never judge a sound by feel and never tell the user "it sounds good". Measure every take,
show the numbers, and hand the user a short list of things to check with headphones and on a phone speaker.

## 0. Licence and plan (before spending credits)

- Ask where the game ships (Horizon world, other stores, ads, trailers): this decides which ElevenLabs plan the
  output needs. At the time of writing, free-plan output was for non-commercial use with attribution and paid plans
  included a commercial licence; terms change, so open ElevenLabs' current terms / pricing page and state what you
  read, with the date, in `SOUND.md`. Never call an unchecked licence fine.
- Note the plan used, the date, and the prompts per kept sound in `SOUND.md`: it is the proof of origin if a
  platform flags a sound.
- Music or SFX the user supplies: ask where it came from and its licence; mark it NOT CONFIRMED until answered.

## 1. Cue list from the game (not from a timeline)

List every moment that needs a sound, from the code and the GDD: input handlers, hit / break / pickup events, UI
buttons and popups, results, countdowns, ambience per screen. Write `cues.json`:

```json
[{"id": "hit", "type": "hit", "desc": "a hammer hits a ceramic piggy bank that does not break",
  "material": "glazed ceramic and coins", "avoid": ["wood", "glass ring"], "often": true},
 {"id": "tap", "type": "ui_tap", "desc": "a finger taps a cartoon button"},
 {"id": "charge", "type": "build_up", "desc": "a hammer charges up a power swing", "dur": 1.2}]
```

`often: true` = fires many times a minute (hits, coins, taps): it gets more takes and plays 2-3 variants.

| Cue type | Category | Length | Peak | Timing in game |
|---|---|---|---|---|
| hit | impact | 0.12-0.6 s | -3 dBFS | on the hit frame |
| break | break | 0.35-1.4 s | -3 dBFS | on the hit frame; **replaces** the hit sound, never both |
| pickup | pickup | 0.12-0.7 s | -6 | when the item is collected |
| success | ding | 0.5-1.6 s | -5 | on the result |
| fail | fail | 0.5-1.6 s | -6 | on the result |
| ui_tap | click | 0.03-0.15 s | -12 | on press |
| appear | pop | 0.08-0.4 s | -8 | on the frame it appears |
| movement | whoosh | 0.15-0.7 s | -9 | starts 2 frames (~33 ms) early; length = the move |
| tick | tick | 0.03-0.15 s | -14 | on the tick |
| build_up | riser | 0.6-3.5 s | -6 | **ends** on the hit: start at hit time minus its length |
| ambience | ambience | 8-30 s loop | -35 LUFS | under everything |

The levels are relative: the hit is the loudest thing, UI is far below it, so the game sounds mixed even with every
Sound component at volume 1. Music files at -16 LUFS with the music volume around 0.3-0.4 sit under the hits; check
on a phone speaker. Priority when things collide: voice > gameplay SFX > UI > music.

## 2. Plan and prompts (the user approves before anything is generated)

```bash
python scripts/sfx_plan.py cues.json plan --palette "cartoony, bright, clean"
```
`plan.md` lists per cue: category, length, peak, timing, takes, and the exact ElevenLabs prompt, plus the credit
estimate. Show it to the user and wait for an OK. The **palette** words go into every prompt so all sounds belong to
one family (the "default kit" idea: one approved sound per category first, then every later sound is compared with
it).

Prompt shape (built by the script, edit freely): `Casual mobile game, <palette>: <what happens, physically>. Only
<material> sounds, no <things the model likes to add>, <category shape>, about <n> seconds, no music, no voice, no
reverb.` The category shape carries the timing words that matter: "the hit at the very start", "swells to a peak at
the very end", "one hit only".

## 3. Generate (ElevenLabs MCP)

For each cue in `plan.json`, one `creative_generate_in_flow` call with the cue's `elevenlabs` fields and `prompt`,
all on one flow. First call with `estimate_only: true` to confirm the price. Never re-send a call to retry. Poll
`creative_get_flow_run_status`; download each `content_url` right away (it expires):

```bash
python scripts/audio_prep.py takes --plan plan/plan.json hit_1="<url>" hit_2="<url>" ... tap_1="<url>" room_1="<url>"
```
With `--plan`, each take gets its category's peak, and ambience is set to -35 LUFS. Name takes `<cue id>_<n>`.

## 4. Measure

```bash
python scripts/measure_takes.py takes --plan plan/plan.json
```
Per take: length, start delay, peak, brightness, tail. Flags: LATE START (> 15 ms of silence before the sound, it
will feel late in game), LENGTH outside the category range, PEAK off target, CLIP, LONG TAIL, OFF-FAMILY (much
brighter or darker than the other takes of the same category). A flagged take is not necessarily bad, but say why
before offering it. Regenerate only with the user's OK (credits).

## 5. Pick (the user's ears)

```bash
python scripts/listen_page.py takes --title "<feature> sounds" --note "pick one per cue, two or three for hits"
```
The page shows the numbers and flags under each take; **Repeat x6** plays a take as it will be spammed in game;
the picks line is copied back into the chat. For `often` cues keep 2-3 takes and play one at random with +-5 %
pitch, so repeats do not sound like a machine gun. Put the game's current sound next to the new takes when
replacing one.

## 6. Wire and prove

- Rename kept takes per convention and wire them (one moment = one sound; break replaces hit; risers start early so
  they end on the hit; whooshes start 2 frames early).
- Write `SOUND.md`: licence check (plan, date, what the terms page said), cue -> file -> prompt table, measured
  numbers, the takes kept per cue.
- Give the user **5 things to check** with headphones and on a phone speaker, the riskiest first: the most frequent
  sound spammed fast, any break that might double with a hit, the longest sound (riser / ambience loop seam), the
  loudest moment against the music, one UI sound at low volume. Do not say it sounds good.
