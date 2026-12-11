# Match-3 Gem (Xmas Zen): project notes

Unity 6 (6000.3.7f1), built-in render pipeline, 2D. A calm Christmas match-3 for relaxed players
(target audience: adults 35+ who like gentle, unhurried puzzles). Main scene: `Assets/Scenes/Match3Gem.unity`;
level editor scene: `Assets/Scenes/Match3Gem_LevelEditor.unity`.

This file records what Claude (Claude Code) changed in the project on 2026-12-11, how it works, and the tools
used, so a person or a later Claude session can pick it up.

---

## 1. What was added

### Special gems
| Match | Creates | Fires |
|---|---|---|
| 4 in a line | Line bomb (stripes; horizontal match -> clears a column, vertical -> a row; flip with `lineBombPerpendicularToMatch`) | when matched or hit by a blast |
| L / T / + shape | Square bomb (gift ribbon, 3x3; `squareBombRadius`) | when matched or hit |
| 5 in a line | Colour bomb (rainbow bauble) | swap with any gem: clears every gem of that type |
| 2x2 square | Seeker (snowflake): clears a plus around itself, then flies to a random gem | when matched or hit |

**Swapping a special with any gem fires it right away** (no match needed, costs one move;
`Match3Config.swapFiresSpecials`, untick for strict Candy Crush rules where it must be matched). The special
fires from the cell it moved into; any match the other gem made resolves after the blast and the refill.

**Combos (swap two specials):** line+line = row + column; line+square = 3 rows + 3 columns; square+square = 5x5;
seeker+seeker = 3 seekers; seeker+line/square = seeker carries that blast to where it lands;
colour bomb+special = every gem of that colour becomes that special and fires; colour bomb x2 = whole board.

Chain reactions: a special hit by a blast fires in the next wave (`BoardGameplay.IEProcessActivations`).

### Rules and scoring (`Match3Config`)
- Match: gems x 600 x (1 / 2 / 3 for 3 / 4 / 5+ or L/T); blasted gems 300 each; cascades add x0.5 per step (cap x3).
  Each matched group is scored on its own (the old code added up all groups of a cascade as one).
- Win as soon as the target is reached; leftover moves play a **bonus finale** (gems become line bombs and fire,
  +500 per move), then the win popup. Out of moves below target = lose.
- Help for players: tap a gem then a neighbour to swap (as well as swiping), a gentle hint after 6 s idle,
  swipe threshold in cells, presses on UI buttons never touch the board.

### Home screen (main menu) and UI theme
Layout follows a mobile match-3 home screen (no stars counter, no story button):
- **Top bar**: coin pill ("140", mock), heart pill (heart "5" + "Full", mock), red settings button. Tapping the coin
  or the heart pill opens the Shop tab. Values are static text (UI assignment, no economy logic).
- **Bottom tab bar** in this order: Achievement (locked) -> Shop -> Home -> Leaderboard ("Ranking") -> Challenge
  (locked). Tapping a tab slides the middle content left / right (`HomeScreen`: page i sits at anchors (i,0)-(i+1,1),
  the content moves by -i * viewport width, eased) while the background stays put; a red tile glides under the
  selected tab, whose icon grows / lifts and shows its label. Locked tabs show a padlock near the top middle;
  tapping them wiggles the icon and floats "Coming soon" (`FloatingText`, kept inside the screen).
- **Home**: the logo + a big green "LEVEL 2" button (text from the level name).
- **Shop** (mock): 3 cards (3 Hearts / 5 Hearts / Unlimited Hearts 1 hour) with coin price buttons; pressing gives
  feedback (bounce, click) but buys nothing (`ShopPage`).
- **Leaderboard**: fake players (editable list on `LeaderboardPage`) + the player's real best score for the
  level (`PlayerProgress`, saved in PlayerPrefs when a level ends, win or lose), ranked and highlighted in gold;
  gold / silver / bronze medals for the top 3. Before any game the player row says "Play to set a score!".
- **Settings** popup: Music, Sound, Vibration switches (`XmasToggle`), all working and saved (music fades,
  `SoundManager.MuteMusic/MuteSound`, `PlayerProgress.VibrationOn`; vibration buzzes on big blasts and on a win, on
  phones only). The menu snow fades out while it is open.
- **Theme**: UI kit made in the Figma file (page "UI Kit"): 12 icons generated with Figma AI (coin, heart, gear,
  gingerbread home, gift shop, holly trophy, star medal, candy canes, padlock, music note, jingle bell, snowflake
  phone) + buttons, pills, panels, rows, bottom bar, tab tile, toggles, close / plus, ribbon, medals, avatar ring,
  snow cap, heart packs. PNGs in `Assets/Textures/UI/{Icons,Frames,Shop}` (frames are 9-sliced).
  All 36 pieces are PNG exports of the Figma frames (every frame has PNG export settings, scale 1). The Figma
  Starter plan allows 20 MCP read calls per month, so they were exported over two accounts with access to the file.
  To change a piece: edit it in Figma and export the frame over the PNG with the same name (the `.meta` keeps the
  sprite links and 9-slice borders). `Tools/render_ui_kit_fallback.py` still draws local stand-ins from the same specs.
- **Font**: Lilita One (`Assets/Fonts`, SIL Open Font License, `LilitaOne-OFL.txt`) as a TMP font asset with an
  outline + soft shadow material (`LilitaOne SDF - Outline.mat`) on every UI text and the floating score.
  Text on the cream panels is deep red instead of white.
- Gameplay HUD, back-to-home button, win / lose popups (ribbon title, trophy / heart, green Retry) use the same kit.
- Built by **Tools > Match3 > Build Home UI** (`Match3HomeUISetup`, also run by Setup Xmas Polish): only builds what
  is missing (delete "BottomBar" under MainMenuRoot to rebuild the home screen), fills empty sprite slots, never
  replaces values you changed. Every button has `UIButtonFeel` (soft press bounce).

### Look and feel
- **Menu logo "MerryXmatch-3"**, designed in Figma (file "MerryXmatch-3 Logo",
  https://www.figma.com/design/BBHcLxYp3aL5QdHzAb4PvQ): "Merry" in Mountains of Christmas Bold (gold gradient,
  white outline, tilted), "Xmatch-3" in Lilita One (candy-red gradient, green X, gold -3, white outline, 3D
  shadow), an AI-generated holly sprig (Figma generate_vector_illustration), sparkles and snowflakes. Exported
  as a transparent PNG to `Assets/Textures/Logo/logo_merryxmatch3.png`; shown by the "Logo" image under
  MainMenuRoot (with `UIGentleFloat`, a slow bob + breathing scale). The old "Title" text is kept, switched off.
  To change the logo: edit it in Figma, export the frame as PNG over that file.
- **Christmas-night background**: `BgNightGradient` (deep night sky -> indigo -> warm glow) and
  `BgChristmasLights` (blurred Christmas lights along the bottom, aspect-locked so they stay round) under
  CanvasBG; the original snowflake pattern (BgTop / BgBot) is kept as a soft frost at 35% opacity.
  The home screen uses the same look, drawn by the menu panel itself (MainMenuRoot's Image = the night
  gradient, plus "MenuFrost" and "MenuChristmasLights" children), so it stays opaque over the board and fades
  in / out with the menu.
- **Readable board**: cell tiles tinted deep winter navy in a soft checkerboard, a dark rounded panel with a
  frosty rim under the board (`board_panel.png`, 9-sliced), blocked cells as see-through holes. Gems and
  effects now stand out (they were light-on-white before). All colours in `Match3VfxConfig` > Board look.
- **Effects** (rebuilt): additive glows, quick white impact flashes, shockwave rings racing outwards,
  gem-coloured shards with gravity + spin, swirling sparkles when a special forms, a glowing comet that
  travels along a line blast as the gems clear, a charge-up (swell + brighten + wobble) before any special
  fires, gems flash brighter as they pop, and a gentle camera nudge on big blasts
  (`Match3VfxConfig.cameraShake`, 0 = off).
- Every visible change is eased with DOTween (nothing pops or is cut): menu <-> game (CanvasGroup fades),
  popups, "Target reached!" banner, board build / exit waves, swap, merge into a special, clear (squash, shrink,
  fade), falling with a soft landing squash, refill, shuffle, score count-up, music fades.
  Checked at runtime: the menu fades 0 -> 1 over ~0.34 s with sine easing.
- Light background snowfall ("Snowfall (background)" in the scene, ~4.5 flakes/s, drifting, behind the board).
- Snow on the main menu ("Snowfall (menu)", drawn on the UIFront sorting layer above the menu canvas, bigger and
  brighter flakes). `GameUI.m_menuSnow` fades it in with the menu (pre-warmed, ~0.65 s) and out when Play is
  pressed, then stops and clears it, so it never covers the board.
- Floating score text, line beams (stop at the board edge), colour rays, seeker flight with trail.
- Per-part effect timing: `FxSpriteAnim` on a child sprite of a VFX prefab overrides delay / fade / scale /
  spin for that part; `FxPlayer.m_untintedParticles` keeps e.g. the snow powder white.

### Level set, example levels, level editor
- **Level set**: "--- GameMaster" > `m_levels` (Inspector "Levels") is the play order. Winning moves on to the next
  level (the win popup's button reads "Next", `m_nextLevelButtonText`); after the last level it loops to the first.
  Empty list or one level = the old single-level behaviour (`m_selectedLevel`, button stays "Retry"). The position is
  saved in PlayerPrefs `Match3_LevelIndex` (`PlayerProgress.LevelIndex`, wrapped by `GameMaster.SelectLevel`), so
  delete that key (Edit > Clear All PlayerPrefs) to start from level 1 again. On Next the board leaves, the camera
  tweens (`DOMove` + `DOOrthoSize`, `m_cameraReframeDuration`) to the new board size, then the new board is built.
- **Example levels** (`Assets/ScriptableObjects/LevelSO`), current set order:
  `Level_01_FirstSnow` (6x6, 15 moves, 8,000, 4 gem kinds, one preset line bomb, showGuide) -> `level-2` (the
  original 5x5, levelName now "Level 2"; its save key is still the asset name) -> `Level_03_ChristmasTree` (7x9
  tree-shaped board, colour bomb as the star) -> `Level_04_SnowWreath` (8x8 wreath, 2x2 hole, 4 preset seekers) ->
  `Level_05_SleighTracks` (8x8, two short walls, line bomb at each end) -> `Level_06_GingerbreadHouse` (8x9, two gift
  boxes on the roof, windows, door) -> `Level_07_Snowman` (7x10, seeker eyes, one-cell neck, striped button) ->
  `Level_08_StarryNight` (9x9 diamond, colour bomb centre, gift boxes on the points). Moves / targets are starting
  values, not playtested. The menu appends newly created example levels to a non-empty GameMaster list. Built by **Tools > Match3 > Create Example Levels** (`Editor/Match3ExampleLevels.cs`)
  from text layouts (`.` random, `#` blocked, S/H/D/X/C fixed gem, suffix h/v/b/c/s special); only missing assets
  are created, and GameMaster's list is filled only when it is empty.
- **Level editor** (`LevelEditorTool`, scene `Match3Gem_LevelEditor`, Play Mode): hover a cell, 1-5 gem, 6/0
  random, H/V/B/C/S special, N no special, right click paints the cell type, Tab next cell type; G fixed no-match
  fill, F all random, X clear specials, L reload after a size change, [ ] previous / next level of its list.
  Draws the game's checkerboard colours and special overlays (`GemView`), shows the keys in "HelpText", saves the
  asset on level switch and when Play Mode stops (`AssetDatabase.SaveAssetIfDirty`).
- Fixes found on the way: preset specials were invisible at board build (the special's pulse tween fought
  `GemView.Appear` over the overlay alpha; Appear now pauses it and restarts it after); refill gems now start just
  above each column's top open cell, so on shaped boards they don't fly across blocked rows.

### How-to-play guide panel (Level 1)
- `GuidePanel` ("GuidePanel" under the gameplay canvas, linked on "--- GameMaster" > `m_guidePanel`): pages of
  title (on the ribbon) + picture + one line of text, a Next button ("Let's play!" on the last page, closes it), page
  dots made from a template, an X to close. Opens with a fade + soft pop; page turns slide / fade the content.
- Shown after the board is built when the level's `showGuide` is ticked (on for Level 1, every time it starts);
  `GameMaster.InitiateGame` waits for `GuidePanel.IEShow()` before PlayerMove, the dim backdrop blocks the board.
- 8 pages: swap, match 3, striped gem, gift box, rainbow bauble, snowflake, use your specials, reach the target.
  Pictures `Assets/Textures/UI/Guide/guide_0*.png` are drawn by `Tools/gen_guide_images.py` from the gem sprites,
  special overlays and Lilita One; edit titles / pictures / texts in the GuidePanel Inspector. Built by
  `Match3HomeUISetup.BuildGuide` (Build Home UI) when no GuidePanel exists: delete it to rebuild.

### Audio (ElevenLabs)
16 cues x 3-4 takes of Christmas SFX (music box, celesta, sleigh bells, soft snow) + 2 calm 120 s music loops,
trimmed / levelled / OGG. Provisional picks are wired in `Match3AudioConfig`; every take is in the project so
any pick can be swapped in the Inspector. Details, prompts, levels: `Audio-work/SOUND.md`.
Licence for the ElevenLabs plan was not re-checked: read the plan's terms before a commercial release.

### Fixes along the way
- Board regeneration retries now re-roll (they used to keep the first layout); no 2x2 squares at start.
- O(1) cell lookup (`BoardGenerator.m_cells`) instead of a list search per cell.
- Released clear particles are destroyed (they used to pile up for the whole game).
- `CustomGrid2D` is a plain class (Unity warned on `new` of a MonoBehaviour).
- Sound / music mute is saved in PlayerPrefs (old TODO in `SoundManager`).
- Retry stops a move or win/lose sequence still running, so no stale popup can appear.
- DOTween capacity raised at start (big combos run hundreds of tweens).
- FX materials: the project uses Linear colour space, where the legacy particle shaders' default 0.5 grey tint
  renders ~43% dark; `_TintColor` is 0.7354 grey instead (the setup tool picks it from the colour space).

---

## 2. Where things are

| Path | What |
|---|---|
| `Assets/Scripts/GameMaster.cs` | flow: menu, score, moves, win / finale / lose, retry / next level, level set, music |
| `Assets/Scripts/-Board Management/BoardGameplay.cs` | rules: input, match shapes, specials, combos, blast waves, gravity, shuffle, hint, finale |
| `Assets/Scripts/-Board Management/BoardVisual.cs` | everything drawn on the board (all tweens + VFX spawns) |
| `Assets/Scripts/-Board Management/BoardGenerator.cs` | runtime copy of the level, generation, possible-move search |
| `Assets/Scripts/-Board Management/Match3Types.cs` | `MatchGroup`, `Activation`, `BlastKind` |
| `Assets/Scripts/GameUI.cs` | HUD, menu, popups, banner (CanvasGroup fades) |
| `Assets/Scripts/-UI/` | `HomeScreen`, `TabButton`, `ShopPage`, `LeaderboardPage`, `SettingsPanel`, `XmasToggle`, `FloatingText`, `UIButtonFeel`, `PlayerProgress` |
| `Assets/Scripts/Editor/Match3HomeUISetup.cs` | **Tools > Match3 > Build Home UI** |
| `Assets/Scripts/-VFX/` | `GemView` (one gem's look), `FxPlayer` (generic VFX prefab player), `ScorePopup`, `SnowfallEffect` |
| `Assets/Scripts/-ScriptableObject/Match3*Config.cs` | config asset types |
| `Assets/Scripts/Editor/Match3XmasSetup.cs` | **Tools > Match3 > Setup Xmas Polish** |
| `Assets/Scripts/Editor/XmasFxImportSettings.cs` | import rules for the FX textures / new audio folders |
| `Assets/Scripts/Editor/Match3ExampleLevels.cs` | **Tools > Match3 > Create Example Levels** (layouts in the file) |
| `Assets/Scripts/LevelEditorTool.cs` | level editor (scene `Match3Gem_LevelEditor`) |
| `Assets/Scripts/-UI/GuidePanel.cs`, `Tools/gen_guide_images.py` | How-to-play guide panel and its pictures |
| `Match3Game_Report_Source.html` / `_EN.html` | course report, Vietnamese / English (features, design, tests, player + project guide); screenshots in `Docs/report-images/` |

### Change things in the Inspector (no code)
- `Assets/ScriptableObjects/Config/Match3Config.asset`: scores, rules, finale, hint, all timings.
- `Assets/ScriptableObjects/Config/Match3VfxConfig.asset`: special-gem sprites, every VFX prefab, gem tint colours.
- `Assets/ScriptableObjects/Config/Match3AudioConfig.asset`: each sound (several clips, volume, pitch spread), music + volumes.
- `Assets/FX/Prefabs/Match3/*`: VFX prefabs; fade / scale / tint timings on the `FxPlayer` of each root.
- `Assets/Prefabs/GemPrefab.prefab`: `GemView` + `overlay` / `frame` children.
- Scene: "Snowfall (background)" (normal ParticleSystem; authored for camera size 5, scaled to the camera),
  "Snowfall (menu)" (linked to GameUI), "UI-target-reached-banner" under Match3UI, config links on "--- GameMaster".

**Tools > Match3 > Setup Xmas Polish** creates any of the above that is missing and only fills empty fields,
so it never overwrites edits. Delete an asset / object to have it rebuilt.

### Replacing art
Textures in `Assets/Textures/XmasFX/` (FX, special gems, board panel, `bg_xmas_night.png`,
`bg_xmas_lights.png`) are drawn by `Tools/gen_xmas_textures.py` (Python + Pillow;
`--force` to redraw). Drop a PNG with the same name to replace one; files dropped in that folder import as
sprites, 1 unit across. Highest value to replace: the five `special_*.png` (512x512, transparent).

---

## 3. Claude setup used (in this repo)

- `.mcp.json`
  - `unity-editor-mcp`: `unity mcp` (Unity CLI). Needs the **Unity Pipeline** package (`com.unity.pipeline`,
    already in `Packages/manifest.json`) and the Editor open on this project. If calls hang after entering Play
    Mode, bring the Unity window to the front: Unity throttles a background Editor.
  - `elevenlabs`: ElevenLabs MCP (sign in through `/mcp`). Generations spend credits.
- `.claude/skills/`
  - `transition-smoothness`: audit and rules for eased transitions (used for every show / hide / clear).
  - `elevenlabs-audio`: sound pass: cue list -> prompts -> generate -> trim / level -> measure -> listening page.
- `Tools/qa/` (run with Unity MCP `script_eval` or `unity` CLI in Play Mode):
  `play.cs` presses Play; `setboard.cs` lays out `board.txt` and makes one real swap through `BoardGameplay`
  (letters S/H/D/X/C, suffix h/v/b/c/s for specials; see the file header). Slow time with
  `runtime_set_time_scale` and capture with `capture_game_view source=camera` to see VFX.
- `Audio-work/`: `cues.json`, `plan/` (prompts, targets), `SOUND.md`. Raw takes + listening page
  (`Audio-work/takes/index.html`) are local only (git-ignored).

## 4. Verified / not verified
Verified in Play Mode (scripted swaps + camera captures): line bomb, square bomb, colour bomb, seeker creation;
seeker firing and flight; line+square, colour bomb+line, colour bomb x2 combos; scores for each; finale and win
popup; retry exit / rebuild; menu fade; hint; 0 console errors.
Not verified: how the sounds sound (pick by ear on the listening page), portrait / phone resolutions,
a frame-by-frame recording check (Unity Recorder + the skill's `frame-jumps.mjs`).

Also verified after the visual pass: background + dark board render as intended; swapping a line bomb with
a normal gem (no match) fires it (row cleared, 1,500 points, one move used); square-bomb swap shows flash,
shockwave, shards, sparkles.

Verified for the home screen (Play Mode, scripted taps + captures, portrait 9:16): home / shop / leaderboard
pages and sliding, tab highlight + labels, locked tabs ("Coming soon" stays on screen), coin / heart pills open
the shop, settings popup + music / vibration switches (state saved and restored), best score ranks the player
(tested with 30,000 -> 5th, then cleared), gameplay HUD, win popup, back to home lands on the Home tab, 0 errors.

Verified for the level set (Play Mode, forced wins + captures): home shows "LEVEL 1"; win popup says "Next";
Level 1 -> 2 -> 3 (tree) -> 4 (wreath) -> back to 1, camera fits each board; preset specials visible; a real move on
the wreath (seeker chain, falls around the hole, refill); level editor loads / switches the 4 levels; 0 errors.
Not verified: painting with real key presses in the level editor (functions called by script), level difficulty.

Verified for the guide + levels 5-8: guide opens when Level 1 starts and the board waits, 8 pages via Next, the
last page's "Let's play!" closes it and play starts, no guide on other levels; levels 5-8 build with their shapes
and preset specials; a real move at Level 8's narrow point (gift fires, refill); 0 errors.

## 5. Open points
- Example levels' moves / targets are not playtested (level 2's 10,000 is easy with specials).
- Gems falling down a column pass visually over blocked cells in the middle of the column (original behaviour).
- When updating features, update both course reports (`Match3Game_Report_Source.html` and `_EN.html`) together.
