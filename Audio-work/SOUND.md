# Sound pass: Match-3 Xmas Zen

Generated with ElevenLabs (MCP connector), 2026-12-11, account tier: Creator (paid).
Licence: not re-checked in this session. Read ElevenLabs' current terms for the Creator plan before shipping commercially.

Flow (all takes, prompts): https://elevenlabs.io/app/flows/zYNRChszeuWiS4s4jxmc
Cue list: `cues.json` | prompts + targets: `plan/plan.md` | listening page: `takes/index.html` (local only, git-ignored)

## Process
`audio_prep.py`: trimmed silence, 20 ms tail fade, mono 48 kHz, peak per category (UI -12, whoosh -9, pop -8, pickup -6, ding -5, impact -3 dBFS).
Music: loudness -18 LUFS (first pass at -16 clipped), 1.5 s fade at the end, stereo.

## Wired (provisional picks: swap them in Assets/ScriptableObjects/Config/Match3AudioConfig.asset)
| Cue | Files in Assets/SFX/Xmas (sfx-xmas_*) |
|---|---|
| select | select_3, select_1 |
| swap | swap_1, swap_4 |
| swapBack | swap_back_1 |
| match (pitch rises per cascade) | match_1, match_4, match_2 |
| gemPopIn | gem_pop_in_2, gem_pop_in_3, gem_pop_in_4 |
| specialCreate | special_create_2 |
| lineBlast | line_blast_3, line_blast_2 |
| squareBlast | bomb_blast_1 |
| colorBlast | color_blast_3 |
| seekerFly | seeker_fly_1 |
| combo | combo_blast_1 |
| button | button_3 |
| panelWhoosh | panel_whoosh_1 |
| targetReached | target_reached_2 |
| win | win_3 |
| lose | lose_3 |
| music | Assets/SFX/Music/music_xmas_zen_1.ogg (alt: _2) |

All takes are in the project, so any pick can be changed in the Inspector without regenerating.
