# KhmerVoice — GTA V in Khmer (story mode)

A ScriptHookVDotNet mod that makes GTA V's story mode speak **Khmer (ភាសាខ្មែរ)**, plus
**KhmerVoice Manager**, a Windows app (Khmer / English, dark / light) that installs and sets it all up.

> Story mode / single player only. Never go into GTA Online with script mods installed
> (the Manager's **GTA Online** page sets the mods aside and puts them back).

**Download:** the newest `KhmerVoice_Manager.zip` is on the
[Releases page](https://github.com/Khmer-Games/GTA-V-Mode/releases). Unzip it, run
`KhmerVoiceManager.exe` and follow the Status page. Script Hook V is not included (its
author doesn't allow sharing it): the Manager tells you where to get it.

## What it does

- **Khmer people:** pedestrians greet you, chat, panic, get angry and cry out in pain in
  Khmer, with male and female voices, lip movement and distance-based volume. The
  game's own English ambient lines nearby are muted. Press **T** to talk to someone.
- **Khmer-script subtitles:** GTA V's fonts have no Khmer letters, so every line also shows
  as a picture of the Khmer text (Koh Santepheap), above the romanized + English subtitle.
- **Phone in Khmer:** Contacts has **Police 117**, **Ambulance 119** and **Fire 118** at the
  end of the list (or dial them on the keypad). A Khmer operator answers, your character
  explains in Khmer and help is sent. Story contacts that no game script answers reply in
  Khmer, and story calls can be heard in Khmer through the live translator.
- **Police & emergency:** police, ambulance and fire units (NumPad 1/2/3), patrols, and a
  police duty mode with callouts, arrests, taking suspects to the station, traffic
  checkpoints and tow trucks to the impound, with a Khmer dispatcher on the radio.
- **Police menu (Numpad /, on duty):** pull over the car ahead or stop a person on foot, then check
  the licence, breath-test, search the car, frisk, write a ticket, arrest or let them go; drivers and
  people answer in Khmer. Call backup (two police cars that follow you and fight with you), ride with a
  partner officer, take on big crimes (gang shootouts, robbery crews, murders, mass brawls), and pick
  Cambodian-style plates for police cars (KHPOLICE, PP 2-1234, KK 2-1234, CAMBODIA). Your partner can
  also drive while you ride: they chase fleeing cars with the siren, go to callouts and your map marker.
  A police team (two officers in their own car) stays with you all shift and drives the suspects you cuff
  to the station, shown on the map, then comes back.
- **Thief mode:** the other side of the law. A Khmer boss phones with jobs: rob a shop, an ATM or a
  Fleeca bank (hold up a teller, cut the vault open, grab the cash), break into houses and apartments,
  steal cars and motorbikes to order, pick pockets. Victims, clerks and tellers react in Khmer, witnesses
  call the police, and the loot is yours once you get away.
- **Thief menu (Numpad -):** jobs, tools and settings in one place. Pry open parking meters, payphones,
  vending machines and tills, grab bags from parked cars, kick doors in, crack safes (stethoscope, drill or
  thermal charge). Hire a crew: a driver who brings a getaway car and drives you away, a gunman who fights
  and covers hostages, and a hacker who opens things faster. Plan heists at a hideout table: a Fleeca with
  the crew, an armoured truck, a shop spree or an ATM run, quiet or loud, then split the money.
- **Menu (Numpad \*):** god mode, money, weather and time, teleport, spawn cars (add-on cars
  too), seatbelt, a digital speedometer, story-mission skip / replay tools, and every setting.
- **Live translate (optional):** game subtitles spoken in Khmer by a local translator
  (`live/khmerlive.py`; its models are not part of this repository).

## KhmerVoice Manager

| Page | What it does |
|---|---|
| Status | Checks the game, Script Hook V, ScriptHookVDotNet, BattlEye and the mod; installs / updates KhmerVoice |
| Settings | Every `KhmerVoice.ini` setting, with switches |
| Cars | Paste a gta5-mods.com car or paint job link: the Manager catches the download, checks it against the page's VirusTotal hash, finds the spawn name, adds it to the in-game Spawn menu, and installs it with ModDropV's installer (a separate free download) |
| Voices | The voices that are installed |
| GTA Online | Sets every mod aside for online play, and puts them back |

The header switches the app between **ខ្មែរ / English** and **Dark / Light**.

## Build from source

Needs Visual Studio Build Tools (C# compiler) and .NET Framework 4.8.

```powershell
.\build.ps1 -Enhanced -Install      # the mod: dist\KhmerVoice.dll, installed into GTA V Enhanced\scripts (game closed)
.\manager\build_manager.ps1         # the app: KhmerVoiceManager.exe
.\manager\make_share_zip.ps1        # the release zip: dist\KhmerVoice_Manager.zip
```

`make_share_zip.ps1` also bundles ScriptHookVDotNet Enhanced (zlib licence) from
`manager\loaders\ScriptHookVDotNet-Enhanced` — download it from
github.com/Chiheb-Bacha/ScriptHookVDotNetEnhanced and unzip it there first.
The DLL is compiled against the official ScriptHookVDotNet v3.6.0 API, so the same file
loads on GTA V Legacy and Enhanced.

| Path | What it is |
|---|---|
| `src/` | C# source of the mod |
| `KhmerVoice/phrases.tsv` | Every Khmer line (category, Khmer, romanized, English) |
| `KhmerVoice/voices/<voice>/` | MP3s for 3 male + 3 female voices; `phone/` holds phone-line WAVs |
| `KhmerVoice/text/` | The Khmer-script subtitle pictures |
| `tools/generate_voices.py` | Makes the MP3s from `phrases.tsv` (Microsoft Khmer neural TTS, `pip install edge-tts`) |
| `tools/make_phone_clips.py` | Makes the phone-line WAVs |
| `tools/make_khmer_text.ps1` | Makes the subtitle pictures (needs the Koh Santepheap font and Edge or Chrome) |
| `manager/` | KhmerVoice Manager (C# WinForms); `lang/km.tsv` holds its Khmer text, `fonts/` its OFL fonts |
| `live/` | The optional live translator companion |
| `KhmerVoice.ini` | Default settings |

## Add or change lines

1. Edit `KhmerVoice/phrases.tsv`: `category<TAB>Khmer<TAB>romanized<TAB>English`.
2. `python tools\generate_voices.py`, `python tools\make_phone_clips.py` and
   `powershell -File tools\make_khmer_text.ps1`.
3. `.\build.ps1 -Enhanced -Install` again. In the game, **Insert** reloads the scripts.

You can also record real voices: save MP3s with the same names (e.g.
`voices\male_a\greet_3.mp3`), or add a folder whose name starts with `male_` or `female_`.

## Troubleshooting

- Nothing happens: check `ScriptHookVDotNet.log` in the game folder, and
  `Documents\KhmerVoice\error.log` (the mod keeps its logs there: the game holds its own folder's files while it runs).
- The game crashes on start right after a game update: Script Hook V is out of date for
  your game version; wait for its author's update.
- A car isn't in the Spawn menu: close GTA V and open the Manager's Cars page; it adds
  entries it couldn't write while the game was running.
