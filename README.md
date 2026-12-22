# KhmerVoice — NPCs speak Khmer in GTA V (story mode)

A ScriptHookVDotNet script mod. Pedestrians greet you, chat, panic, get angry and
cry out in pain in **Khmer (ភាសាខ្មែរ)**, with male/female voices, distance-based
volume, lip movement and romanized + English subtitles. The game's own English
ambient lines for nearby NPCs are muted.

> Story mode / single player only. Never go into GTA Online with script mods installed.

## What's in this folder

| Path | What it is |
|---|---|
| `src/` | C# source of the mod |
| `KhmerVoice/phrases.tsv` | All Khmer lines (Khmer, romanized, English), by category |
| `KhmerVoice/voices/<voice>/` | Generated MP3s, 3 male + 3 female voice variants |
| `tools/generate_voices.py` | Makes the MP3s from `phrases.tsv` (Microsoft Khmer neural TTS) |
| `KhmerVoice.ini` | Settings (keys, volume, subtitles…) |
| `build.ps1` | Builds `dist\KhmerVoice.dll` and can install everything |

## 1. Install the script loaders (once)

1. **ScriptHookV** (by Alexander Blade) — copy `ScriptHookV.dll` and `dinput8.dll`
   into your GTA V folder
   (`C:\Program Files (x86)\Steam\steamapps\common\Grand Theft Auto V`).
   It must match your game version; after a game update wait for a new ScriptHookV.
2. **ScriptHookVDotNet v3** (from its GitHub releases page) — copy
   `ScriptHookVDotNet.asi`, `ScriptHookVDotNet2.dll`, `ScriptHookVDotNet3.dll`
   into the same GTA V folder. Requires .NET Framework 4.8.
3. Your game folder has BattlEye. In Steam: GTA V → Properties → Launch options →
   add `-nobattleye`, then pick **Story Mode** only.

## 2. Build and install the mod

```powershell
cd D:\GameMode
.\build.ps1 -Install
```

This compiles `dist\KhmerVoice.dll` and copies into `GTA V\scripts\`:

```
scripts\KhmerVoice.dll
scripts\KhmerVoice.ini
scripts\KhmerVoice\phrases.tsv
scripts\KhmerVoice\voices\male_a\greet_1.mp3 ...
```

(Different game folder? `.\build.ps1 -GtaDir "E:\Games\GTAV" -Install`.)

## 3. Play

| Key | Action |
|---|---|
| **T** | Talk to the nearest NPC (or the one you aim at). You greet them in Khmer, they answer. |
| **F9** | Turn the mod on/off |

Automatic reactions:

- **Aim a gun at someone** → `កុំបាញ់ខ្ញុំ!` (Don't shoot me!), `ជួយផង!` (Help!)
- **Bump into / hit someone with a car** → `មើលផ្លូវផង!` (Watch where you're going!)
- **Hurt someone** → `អូយ!` / `ឈឺណាស់!`
- **Fleeing NPCs** scream in Khmer
- **Nearby NPCs chat** on their own every few seconds

Change keys, volume, distances and subtitle mode in `scripts\KhmerVoice.ini`.

## Add or change lines

1. Edit `KhmerVoice/phrases.tsv` — one line per phrase:
   `category<TAB>Khmer<TAB>romanized<TAB>English`.
   Categories: `greet`, `chat`, `fear`, `angry`, `pain`, `thanks`.
2. Regenerate the audio:
   ```powershell
   pip install edge-tts
   python tools\generate_voices.py --force
   ```
3. Run `.\build.ps1 -Install` again (copies the new audio).

**Real voice actors:** record your own MP3s and save them with the same names
(e.g. `voices\male_a\greet_3.mp3`). Add more voices by creating new folders whose
name starts with `male_` or `female_`; the mod picks one per NPC by gender.

## Limitations

- GTA V's fonts can't draw Khmer script, so subtitles are romanized Khmer + English.
- Only ambient pedestrian speech is replaced. Story mission cutscenes and phone calls
  keep their original audio (that would need replacing the game's `.awc` audio
  archives with OpenIV, which is a much larger project).
- The voices come from text-to-speech; for the most natural result, record real voices.

## Troubleshooting

- Nothing happens: check `GTA V\ScriptHookVDotNet.log` for errors, and that
  `scripts\KhmerVoice\voices\` contains the MP3 folders.
- Game crashes on start right after an update: ScriptHookV is out of date for your
  game version.
- Press **Insert** in-game to reload all .NET scripts after changing the ini.
