// KhmerVoice - in-game cheat & mod menu (story mode only).
// Original menu drawn with game natives: player cheats, vehicles, world, and the
// police & emergency mode switches. Open with Numpad * (MenuKey in KhmerVoice.ini).
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives used by the menu, called by raw hash.</summary>
    internal static class CM
    {
        public const Hash SET_PLAYER_INVINCIBLE = (Hash)0x239528EACDC3E7DE;
        public const Hash SET_ENTITY_HEALTH = (Hash)0x6B76DC1F3AE6E6A3;
        public const Hash GET_ENTITY_MAX_HEALTH = (Hash)0x15D757606D170C3C;
        public const Hash SET_PED_ARMOUR = (Hash)0xCEA04D83135264CC;
        public const Hash SET_MAX_WANTED_LEVEL = (Hash)0xAA5F02DB48D704B9;
        public const Hash SET_PLAYER_WANTED_LEVEL = (Hash)0x39FF19C64EF7DA5B;
        public const Hash SET_PLAYER_WANTED_LEVEL_NOW = (Hash)0xE0A7D1E497FFCD6F;
        public const Hash CLEAR_PLAYER_WANTED_LEVEL = (Hash)0xB302540597885499;
        public const Hash SET_RUN_SPRINT_MULTIPLIER_FOR_PLAYER = (Hash)0x6DB47AA77FD94E09;
        public const Hash SET_SUPER_JUMP_THIS_FRAME = (Hash)0x57FFF03E423A4C0B;
        public const Hash SET_PED_INFINITE_AMMO_CLIP = (Hash)0x183DADC6AA953186;
        public const Hash SET_EXPLOSIVE_AMMO_THIS_FRAME = (Hash)0xA66C71C98D5F2CFB;
        public const Hash SET_EXPLOSIVE_MELEE_THIS_FRAME = (Hash)0xFF1BED81BFDC0FE0;
        public const Hash SET_FIRE_AMMO_THIS_FRAME = (Hash)0x11879CDD803D30F4;
        public const Hash SET_TIME_SCALE = (Hash)0x1D408577D440E81E;
        public const Hash SET_PED_INTO_VEHICLE = (Hash)0xF75B0D629E1C063D;
        public const Hash SET_VEHICLE_FIXED = (Hash)0x115722B1B9C14C1C;
        public const Hash SET_VEHICLE_DIRT_LEVEL = (Hash)0x79D3B596FE44EE8B;
        public const Hash SET_ENTITY_INVINCIBLE = (Hash)0x3882114BDE571AD4;
        public const Hash SET_VEHICLE_ENGINE_ON = (Hash)0x2497C4717C8B881E;
        public const Hash SET_WEATHER_TYPE_NOW_PERSIST = (Hash)0xED712CA327900C8A;
        public const Hash CLEAR_WEATHER_TYPE_PERSIST = (Hash)0xCCC39339BEF76CF5;
        public const Hash SET_CLOCK_TIME = (Hash)0x47C3B5848C3E45D8;
        public const Hash GET_CLOCK_HOURS = (Hash)0x25223CA6B4D20B7F;
        public const Hash GET_ENTITY_HEADING = (Hash)0xE83D4F9BA2A38914;
        public const Hash GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS = (Hash)0x1899F328B0E12848;
        public const Hash DRAW_RECT = (Hash)0x3A618A217E5154F0;
        public const Hash SET_TEXT_FONT = (Hash)0x66E0276CC5F6B9DA;
        public const Hash SET_TEXT_SCALE = (Hash)0x07C837F9A01C34C9;
        public const Hash SET_TEXT_COLOUR = (Hash)0xBE6B23FFA53FB442;
        public const Hash SET_TEXT_WRAP = (Hash)0x63145D9C883A1A70;
        public const Hash SET_TEXT_RIGHT_JUSTIFY = (Hash)0x6B3C4650BC8BEE47;
        public const Hash BEGIN_TEXT_COMMAND_DISPLAY_TEXT = (Hash)0x25FBB336DF1804CB;
        public const Hash ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME = (Hash)0x6C188BE134E074AA;
        public const Hash END_TEXT_COMMAND_DISPLAY_TEXT = (Hash)0xCD015E5BB0D96A57;
        public const Hash DISABLE_CONTROL_ACTION = (Hash)0xFE99B66D079CF6BC;
    }

    internal sealed class MenuItem
    {
        public string Label;
        public Func<string> Value;     // text on the right (null = none)
        public Action<int> Run;        // 0 = Enter, -1 / +1 = Left / Right
        public bool Header;
    }

    public partial class KhmerVoiceScript
    {
        private Keys _menuKey = Keys.Multiply;   // Numpad *
        private bool _menuOpen;
        private int _menuIndex = 1, _menuTop;
        private List<MenuItem> _menu;

        // cheat state
        private bool _godMode, _neverWanted, _superRun, _superJump, _infAmmo, _vehGod;
        private int _bulletMode;                 // 0 normal, 1 explosive, 2 fire
        private int _timeScaleIdx, _weatherIdx, _spawnIdx;
        private int _nextCheatRefresh;
        private int _pendingSpawn, _pendingSpawnUntil;
        private int _godVeh;                     // the one vehicle made indestructible by the mod

        private static readonly string[] BulletNames = { "Normal", "Explosive", "Fire" };
        private static readonly float[] TimeScales = { 1.0f, 0.6f, 0.3f };
        private static readonly string[] Weathers = { "Game default", "EXTRASUNNY", "CLEAR", "CLOUDS", "OVERCAST", "RAIN", "THUNDER", "FOGGY", "SMOG", "XMAS" };
        // Game vehicles, plus add-on cars from [Menu] AddonVehicles=Name:model;Name:model (added in LoadMenuSettings).
        private string[][] Spawnables =
        {
            new[] { "Sports car", "zentorno" }, new[] { "Supercar", "adder" }, new[] { "Armoured car", "kuruma2" },
            new[] { "Dirt bike", "sanchez" }, new[] { "Sport bike", "bati" }, new[] { "Helicopter", "buzzard2" },
            new[] { "Police car", "police" }, new[] { "Unmarked police (Charger)", "police4" },
            new[] { "Ambulance", "ambulance" }, new[] { "Fire truck", "firetruk" },
        };
        private static readonly string[] Weapons =
        {
            "WEAPON_KNIFE", "WEAPON_PISTOL", "WEAPON_SMG", "WEAPON_ASSAULTRIFLE", "WEAPON_PUMPSHOTGUN",
            "WEAPON_SNIPERRIFLE", "WEAPON_RPG", "WEAPON_GRENADE", "GADGET_PARACHUTE",
        };
        // Controls the menu keys would also trigger: skip cutscene (18), phone (27, 172-177),
        // frontend arrows used by shop menus (187-190), frontend accept/back (191, 194, 201, 202, 215).
        private static readonly int[] MenuBlockedControls = { 18, 27, 172, 173, 174, 175, 176, 177, 187, 188, 189, 190, 191, 194, 201, 202, 215 };

        private void LoadMenuSettings(ScriptSettings s)
        {
            _menuKey = ReadKey(s, "Menu", "MenuKey", _menuKey);
            // Add-on cars first, so they're easy to find. Cars that aren't installed just say "isn't available".
            string extra = s.GetValue("Menu", "AddonVehicles", "") ?? "";
            var list = new List<string[]>();
            foreach (string item in extra.Split(';'))
            {
                int c = item.LastIndexOf(':');
                if (c <= 0 || c >= item.Length - 1) continue;
                list.Add(new[] { item.Substring(0, c).Trim(), item.Substring(c + 1).Trim() });
            }
            list.AddRange(Spawnables);
            Spawnables = list.ToArray();
        }

        private int PlayerId() { return Function.Call<int>(N.PLAYER_ID); }

        // ------------------------------------------------------------ menu definition

        private MenuItem Head(string label) { return new MenuItem { Label = label, Header = true }; }

        private MenuItem Toggle(string label, Func<bool> get, Action<bool> set)
        {
            return new MenuItem { Label = label, Value = () => get() ? "~g~ON" : "~c~OFF", Run = dir => set(!get()) };
        }

        private MenuItem Act(string label, Action act, Func<string> value = null)
        {
            return new MenuItem { Label = label, Value = value, Run = dir => { if (dir == 0) act(); } };
        }

        private List<MenuItem> BuildMenu()
        {
            return new List<MenuItem>
            {
                Head("Player"),
                Toggle("God mode", () => _godMode, SetGodMode),
                Act("Heal + armour", HealPlayer),
                new MenuItem { Label = "Add money", Value = MoneyLabel,
                    Run = dir => { if (dir == 0) AddMoney(); else _moneyIdx = (_moneyIdx + dir + MoneyAmounts.Length) % MoneyAmounts.Length; } },
                Toggle("Never wanted", () => _neverWanted, SetNeverWanted),
                Act("Wanted level +1", RaiseWanted, () => Function.Call<int>(EN.GET_PLAYER_WANTED_LEVEL, PlayerId()) + " star(s)"),
                Act("Clear wanted level", () => Function.Call(CM.CLEAR_PLAYER_WANTED_LEVEL, PlayerId())),
                Toggle("Super run", () => _superRun, SetSuperRun),
                Toggle("Super jump", () => _superJump, v => _superJump = v),
                Toggle("Infinite ammo", () => _infAmmo, SetInfiniteAmmo),
                new MenuItem { Label = "Bullets", Value = () => "< " + BulletNames[_bulletMode] + " >",
                    Run = dir => _bulletMode = (_bulletMode + (dir < 0 ? 2 : 1)) % 3 },
                Act("Give all weapons", GiveWeapons),

                Head("Vehicle"),
                new MenuItem { Label = "Spawn", Value = () => "< " + Spawnables[_spawnIdx][0] +
                        (Function.Call<bool>(EN.IS_MODEL_VALID, HashKey(Spawnables[_spawnIdx][1])) ? "" : " ~c~(not installed)~s~") + " >",
                    Run = dir => { if (dir == 0) SpawnVehicle(); else _spawnIdx = (_spawnIdx + dir + Spawnables.Length) % Spawnables.Length; } },
                Act("Repair vehicle", RepairVehicle),
                Toggle("Indestructible vehicle", () => _vehGod, SetVehicleGod),
                Toggle("Seatbelt", () => _seatbelt, SetSeatbelt),
                Toggle("Speedometer", () => _speedometer, SetSpeedometer),
                Act("Speed unit", ToggleSpeedUnit, SpeedUnitText),

                Head("World"),
                new MenuItem { Label = "Weather", Value = () => "< " + Weathers[_weatherIdx] + " >",
                    Run = dir => { _weatherIdx = (_weatherIdx + (dir < 0 ? -1 : 1) + Weathers.Length) % Weathers.Length; ApplyWeather(); } },
                new MenuItem { Label = "Time of day", Value = () => "< " + Function.Call<int>(CM.GET_CLOCK_HOURS).ToString("00") + ":00 >",
                    Run = dir => { int h = Function.Call<int>(CM.GET_CLOCK_HOURS); Function.Call(CM.SET_CLOCK_TIME, (h + (dir < 0 ? 23 : 1)) % 24, 0, 0); } },
                new MenuItem { Label = "Slow motion", Value = () => "< " + (TimeScales[_timeScaleIdx] == 1f ? "Off" : (int)(TimeScales[_timeScaleIdx] * 100) + "%") + " >",
                    Run = dir => { _timeScaleIdx = (_timeScaleIdx + (dir < 0 ? TimeScales.Length - 1 : 1)) % TimeScales.Length; Function.Call(CM.SET_TIME_SCALE, TimeScales[_timeScaleIdx]); } },

                Head("Teleport"),
                Act("Teleport to map marker", TeleportToMarker),
                new MenuItem { Label = "Teleport to", Value = () => "< " + PlaceNames[_placeIdx] + " >",
                    Run = dir => { if (dir == 0) TeleportToPlace(); else _placeIdx = (_placeIdx + dir + PlaceNames.Length) % PlaceNames.Length; } },
                Act("My position", () => { }, PositionText),

                Head("Story missions"),
                Toggle("Skip on first fail", () => _skipOnFirstFail, SetSkipOnFirstFail),
                Act("Skip this part now", () => StartSkip(false), MissionStatusText),
                Act("Skip whole mission", () => StartSkip(true), SkipRunText),
                new MenuItem { Label = "Play any mission", Value = ReplayPickText,
                    Run = dir => { if (dir == 0) RequestReplay(); else StepReplayPick(dir); } },
                Act("Back up my story saves", BackUpSavesNow),

                Head("Police & emergency"),
                Toggle("Police mode", () => _emEnabled, SetPoliceMode),
                Toggle("Police duty (be a cop)", () => OnDuty, SetDuty),
                Act("Next callout now", NextCalloutNow, DutyStatusText),
                Toggle("Duty uniform", () => _dutyUniform, v => _dutyUniform = v),
                Act("Checkpoint here (set up / pack up)", ToggleCheckpoint, CheckpointText),
                Act("Call a tow truck (car next to you)", CallTowTruck, TowText),
                Act("Drive a tow truck", DriveTowTruck),
                Toggle("Automatic calls", () => _emAuto, v => _emAuto = v),
                Toggle("Police patrols", () => _patrolsEnabled, SetPatrols),
                new MenuItem { Label = "Police car", Value = () => "< " + PoliceCarLabel() + " >", Run = dir => CyclePoliceCar(dir < 0 ? -1 : 1) },
                Act("Call police (117)", () => CallService(Service.Police)),
                Act("Call ambulance (119)", () => CallService(Service.Ambulance)),
                Act("Call fire brigade (118)", () => CallService(Service.Fire)),

                Head("Thief mode"),
                Toggle("Thief mode (be a thief)", () => _thief, SetThief),
                new MenuItem { Label = "Job", Value = () => "< " + ThiefPickText() + " >",
                    Run = dir => { if (dir == 0) StartPickedJob(); else StepThiefPick(dir); } },
                Act("Cancel this job", CancelThiefJob, ThiefJobText),
                Act("Boss: next job now", NextThiefJobNow, ThiefStatusText),
                Toggle("Boss sends jobs", () => _thBossJobs, v => _thBossJobs = v),
                Toggle("Steal anywhere (E / G)", () => _thFree, v => _thFree = v),
                Toggle("Police come after you", () => _thWanted, v => _thWanted = v),

                Head("Phone"),
                Toggle("Khmer emergency numbers 117/119/118", () => _phoneEmergency, v => _phoneEmergency = v),
                Act("How to call", () => Notify("Phone > ~y~Contacts~s~ > go to the end of the list: ~y~Police 117~s~, ~y~Ambulance 119~s~ or ~y~Fire 118~s~ > ~y~Enter~s~. Or the keypad: Contacts > ~y~Space~s~ > ~y~Enter~s~ adds the highlighted digit (arrows move) > ~y~Space~s~ calls."), PhoneHelpText),
                Toggle("Contacts answer in Khmer", () => _phoneContacts, v => _phoneContacts = v),
                Toggle("Your character talks on the phone", () => _phonePlayerTalks, v => _phonePlayerTalks = v),
                Toggle("Story calls in Khmer (live voice)", () => _phoneStoryLive, SetPhoneStoryLive),

                Head("Live Khmer subtitles (test)"),
                Act("Find subtitle reader", StartProbe, () => _subtitleRva != 0 && _probeState == 0 ? "~g~ready" : _probeStatus),
                Toggle("Capture debug overlay", () => _liveDebug, v => _liveDebug = v),
                Toggle("Live translate", () => _liveEnabled, SetLiveEnabled),

                Head("Voices"),
                Toggle("NPC Khmer voices", () => _npcVoices, v => _npcVoices = v),
                Toggle("Khmer script subtitles", () => _khmerText, SetKhmerText),
                Toggle("Mute original NPC voices", () => _muteOriginal, SetMuteOriginal),
                Toggle("All mod voices (F9)", () => _enabled, SetVoicesEnabled),
                Act("Close menu", () => _menuOpen = false),
            };
        }

        // ------------------------------------------------------------ cheats

        private void SetGodMode(bool on)
        {
            _godMode = on;
            Function.Call(CM.SET_PLAYER_INVINCIBLE, PlayerId(), on);
        }

        private void HealPlayer()
        {
            Ped p = PlayerPed();
            if (!PedExists(p)) return;
            Function.Call(CM.SET_ENTITY_HEALTH, p.Handle, Function.Call<int>(CM.GET_ENTITY_MAX_HEALTH, p.Handle), 0, 0);
            Function.Call(CM.SET_PED_ARMOUR, p.Handle, 100);
        }

        private void SetNeverWanted(bool on)
        {
            _neverWanted = on;
            if (on) Function.Call(CM.CLEAR_PLAYER_WANTED_LEVEL, PlayerId());
            Function.Call(CM.SET_MAX_WANTED_LEVEL, on ? 0 : 5);
        }

        private void RaiseWanted()
        {
            if (_neverWanted) { Notify("Turn off ~y~Never wanted~w~ first."); return; }
            int id = PlayerId();
            int level = Math.Min(5, Function.Call<int>(EN.GET_PLAYER_WANTED_LEVEL, id) + 1);
            Function.Call(CM.SET_PLAYER_WANTED_LEVEL, id, level, false);
            Function.Call(CM.SET_PLAYER_WANTED_LEVEL_NOW, id, false);
        }

        private void SetSuperRun(bool on)
        {
            _superRun = on;
            Function.Call(CM.SET_RUN_SPRINT_MULTIPLIER_FOR_PLAYER, PlayerId(), on ? 1.49f : 1.0f);
        }

        private void SetInfiniteAmmo(bool on)
        {
            _infAmmo = on;
            Ped p = PlayerPed();
            if (PedExists(p)) Function.Call(CM.SET_PED_INFINITE_AMMO_CLIP, p.Handle, on);
        }

        private void GiveWeapons()
        {
            Ped p = PlayerPed();
            if (!PedExists(p)) return;
            foreach (string w in Weapons)
                Function.Call(EN.GIVE_WEAPON_TO_PED, p.Handle, HashKey(w), 9999, false, false);
            Notify("Weapons added.");
        }

        private Vehicle CurrentVehicle(Ped p)
        {
            if (!PedExists(p) || !p.IsInVehicle()) return null;
            Vehicle v = CarOf(p.Handle, false);
            return VehExists(v) ? v : null;
        }

        private void RepairVehicle()
        {
            Vehicle v = CurrentVehicle(PlayerPed());
            if (v == null) { Notify("Get in a vehicle first."); return; }
            Function.Call(CM.SET_VEHICLE_FIXED, v.Handle);
            Function.Call(CM.SET_VEHICLE_DIRT_LEVEL, v.Handle, 0f);
        }

        private void SetVehicleGod(bool on)
        {
            _vehGod = on;
            if (on) ProtectCurrentVehicle(PlayerPed());
            else UnprotectVehicle();
        }

        /// <summary>Makes the player's current vehicle indestructible and un-protects the previous one.</summary>
        private void ProtectCurrentVehicle(Ped player)
        {
            Vehicle v = CurrentVehicle(player);
            if (v == null || v.Handle == _godVeh) return;
            UnprotectVehicle();
            Function.Call(CM.SET_ENTITY_INVINCIBLE, v.Handle, true, false);
            _godVeh = v.Handle;
        }

        private void UnprotectVehicle()
        {
            if (_godVeh != 0 && Function.Call<bool>(N.DOES_ENTITY_EXIST, _godVeh) && Function.Call<bool>(N.IS_ENTITY_A_VEHICLE, _godVeh))
                Function.Call(CM.SET_ENTITY_INVINCIBLE, _godVeh, false, false);
            _godVeh = 0;
        }

        private void SpawnVehicle()
        {
            int model = HashKey(Spawnables[_spawnIdx][1]);
            if (!Function.Call<bool>(EN.IS_MODEL_VALID, model)) { Notify("That vehicle isn't available."); return; }
            if (_pendingSpawn != 0 && _pendingSpawn != model) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _pendingSpawn);
            Function.Call(EN.REQUEST_MODEL, model);
            _pendingSpawn = model;
            _pendingSpawnUntil = Game.GameTime + 5000;
        }

        private void FinishSpawn(Ped player)
        {
            int model = _pendingSpawn;
            if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, model))
            {
                if (Game.GameTime > _pendingSpawnUntil)
                {
                    _pendingSpawn = 0;
                    Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model);
                    Notify("The vehicle failed to load.");
                }
                return;
            }
            _pendingSpawn = 0;
            Vector3 pos = Function.Call<Vector3>(CM.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, player.Handle, 0f, 5f, 0.5f);
            float heading = Function.Call<float>(CM.GET_ENTITY_HEADING, player.Handle);
            Vehicle v = Function.Call<Vehicle>(EN.CREATE_VEHICLE, model, pos.X, pos.Y, pos.Z, heading, false, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model);
            if (!VehExists(v)) return;
            Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, v.Handle, 5f);
            Function.Call(CM.SET_PED_INTO_VEHICLE, player.Handle, v.Handle, -1);
            Function.Call(CM.SET_VEHICLE_ENGINE_ON, v.Handle, true, true, false);
            if (_vehGod) ProtectCurrentVehicle(player);
            WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, v.Handle);   // the game owns it from now on
        }

        private void ApplyWeather()
        {
            if (_weatherIdx == 0) Function.Call(CM.CLEAR_WEATHER_TYPE_PERSIST);
            else Function.Call(CM.SET_WEATHER_TYPE_NOW_PERSIST, Weathers[_weatherIdx]);
        }

        private void SetPoliceMode(bool on)
        {
            _emEnabled = on;
            if (!on) DismissAllUnits();
            Notify("Police mode: " + (on ? "~g~ON" : "~r~OFF"));
        }

        /// <summary>Off = NPCs use the game's own (English) voices again.</summary>
        private void SetMuteOriginal(bool on)
        {
            _muteOriginal = on;
            if (on) return;
            foreach (int h in _muted)
            {
                if (!Function.Call<bool>(N.DOES_ENTITY_EXIST, h)) continue;
                Function.Call(N.STOP_PED_SPEAKING, h, false);
                Function.Call(N.DISABLE_PED_PAIN_AUDIO, h, false);
            }
            _muted.Clear();
        }

        private void SetVoicesEnabled(bool on)
        {
            _enabled = on;
            if (!on) { _audio.StopAll(); DismissAllUnits(); }
        }

        /// <summary>Runs every frame (before the voice code), so cheats work even with voices off.</summary>
        private void UpdateCheats(int now)
        {
            Ped player = PlayerPed();
            if (!PedExists(player)) return;
            int id = PlayerId();

            if (_superJump) Function.Call(CM.SET_SUPER_JUMP_THIS_FRAME, id);
            if (_bulletMode == 1) { Function.Call(CM.SET_EXPLOSIVE_AMMO_THIS_FRAME, id); Function.Call(CM.SET_EXPLOSIVE_MELEE_THIS_FRAME, id); }
            else if (_bulletMode == 2) Function.Call(CM.SET_FIRE_AMMO_THIS_FRAME, id);
            if (_pendingSpawn != 0) FinishSpawn(player);
            UpdateTeleport(now);

            if (now >= _nextCheatRefresh)
            {
                // Re-apply once a second: switching character or dying resets these in the game.
                _nextCheatRefresh = now + 1000;
                if (_godMode) Function.Call(CM.SET_PLAYER_INVINCIBLE, id, true);
                if (_neverWanted && Function.Call<int>(EN.GET_PLAYER_WANTED_LEVEL, id) > 0) Function.Call(CM.CLEAR_PLAYER_WANTED_LEVEL, id);
                if (_superRun) Function.Call(CM.SET_RUN_SPRINT_MULTIPLIER_FOR_PLAYER, id, 1.49f);
                if (_infAmmo) Function.Call(CM.SET_PED_INFINITE_AMMO_CLIP, player.Handle, true);
                if (_vehGod) ProtectCurrentVehicle(player);
                ApplySeatbelt(false);
            }

            if (_hpOpen) DrawHeistPlan();
            else if (_menuOpen) DrawMenu();
            else if (_pmOpen) DrawPoliceMenu();
            else if (_tmOpen) DrawThiefMenu();
        }

        /// <summary>Script reload/abort: put the game back to normal.</summary>
        private void ResetCheats()
        {
            // Only undo what the mod changed, so a story mission's own settings are left alone.
            int id = PlayerId();
            if (_godMode) Function.Call(CM.SET_PLAYER_INVINCIBLE, id, false);
            if (_neverWanted) Function.Call(CM.SET_MAX_WANTED_LEVEL, 5);
            if (_superRun) Function.Call(CM.SET_RUN_SPRINT_MULTIPLIER_FOR_PLAYER, id, 1.0f);
            if (_timeScaleIdx != 0) Function.Call(CM.SET_TIME_SCALE, 1.0f);
            Ped p = PlayerPed();
            if (_infAmmo && PedExists(p)) Function.Call(CM.SET_PED_INFINITE_AMMO_CLIP, p.Handle, false);
            if (_weatherIdx != 0) Function.Call(CM.CLEAR_WEATHER_TYPE_PERSIST);
            UnprotectVehicle();
            if (_pendingSpawn != 0) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _pendingSpawn); _pendingSpawn = 0; }
            CancelTeleport();
            ResetSeatbelt();
        }

        // ------------------------------------------------------------ input

        /// <summary>Returns true when the key was used by the menu.</summary>
        private bool HandleMenuKey(KeyEventArgs e)
        {
            if (HandleHeistMenuKey(e)) return true;
            if (HandlePoliceMenuKey(e)) return true;
            if (HandleThiefMenuKey(e)) return true;
            if (e.KeyCode == _menuKey)
            {
                _menuOpen = !_menuOpen;
                if (_menuOpen) { _pmOpen = false; _tmOpen = false; }
                if (_menuOpen && _menu == null)
                {
                    _menu = BuildMenu();
                    // start the Spawn list on a car that is actually installed
                    for (int i = 0; i < Spawnables.Length; i++)
                        if (Function.Call<bool>(EN.IS_MODEL_VALID, HashKey(Spawnables[i][1]))) { _spawnIdx = i; break; }
                }
                return true;
            }
            if (!_menuOpen) return false;

            switch (e.KeyCode)
            {
                case Keys.Up: MoveSelection(-1); return true;
                case Keys.Down: MoveSelection(1); return true;
                case Keys.Left: RunSelected(-1); return true;
                case Keys.Right: RunSelected(1); return true;
                case Keys.Enter: RunSelected(0); return true;
                case Keys.Back: _menuOpen = false; return true;
            }
            return false;
        }

        private void MoveSelection(int dir)
        {
            for (int i = 0; i < _menu.Count; i++)
            {
                _menuIndex = (_menuIndex + dir + _menu.Count) % _menu.Count;
                if (!_menu[_menuIndex].Header) return;
            }
        }

        private void RunSelected(int dir)
        {
            MenuItem item = _menu[_menuIndex];
            if (item.Header || item.Run == null) return;
            try { item.Run(dir); }
            catch (Exception ex) { LogError("menu:" + item.Label, ex); }
        }

        // ------------------------------------------------------------ drawing

        private const int MenuRows = 14;

        private void DrawMenu() { DrawMenuList(_menu, ref _menuIndex, ref _menuTop, "KhmerVoice Menu", 160, 20, 30); }

        /// <summary>Draws a menu (the cheat menu, the police menu) with its title bar in the given colour.</summary>
        private void DrawMenuList(List<MenuItem> menu, ref int menuIndex, ref int menuTop, string title, int tr, int tg, int tb)
        {
            if (menu == null || menu.Count == 0) return;
            foreach (int c in MenuBlockedControls) Function.Call(CM.DISABLE_CONTROL_ACTION, 0, c, true);

            const float x = 0.14f, w = 0.24f, titleH = 0.05f, rowH = 0.032f;
            float y = 0.12f;
            Function.Call(CM.DRAW_RECT, x, y + titleH / 2, w, titleH, tr, tg, tb, 235, false);
            DrawText(title, x - w / 2 + 0.008f, y + 0.008f, 0.6f, 255, 255, 255, 255, false, 0f);
            y += titleH;

            if (menuIndex >= menu.Count) menuIndex = menu.Count - 1;
            if (menuIndex < menuTop) menuTop = menuIndex;
            if (menuIndex >= menuTop + MenuRows) menuTop = menuIndex - MenuRows + 1;
            if (menuTop > 0 && menu[menuTop - 1].Header && menuIndex - (menuTop - 1) < MenuRows) menuTop--;

            for (int i = menuTop; i < Math.Min(menu.Count, menuTop + MenuRows); i++)
            {
                MenuItem it = menu[i];
                bool sel = i == menuIndex;
                float cy = y + rowH / 2;
                if (it.Header)
                {
                    Function.Call(CM.DRAW_RECT, x, cy, w, rowH, 25, 25, 25, 235, false);
                    DrawText(it.Label.ToUpperInvariant(), x - w / 2 + 0.008f, y + 0.004f, 0.34f, 240, 200, 80, 255, false, 0f);
                }
                else
                {
                    Function.Call(CM.DRAW_RECT, x, cy, w, rowH, sel ? 235 : 0, sel ? 235 : 0, sel ? 235 : 0, sel ? 230 : 170, false);
                    int t = sel ? 0 : 255;
                    DrawText(it.Label, x - w / 2 + 0.012f, y + 0.004f, 0.36f, t, t, t, 255, false, 0f);
                    if (it.Value != null)
                    {
                        string v;
                        try { v = it.Value(); } catch { v = "?"; }
                        DrawText(v, 0f, y + 0.004f, 0.36f, t, t, t, 255, true, x + w / 2 - 0.008f);
                    }
                }
                y += rowH;
            }
            Function.Call(CM.DRAW_RECT, x, y + rowH / 2, w, rowH, tr, tg, tb, 235, false);
            DrawText("Arrows move/change  Enter select  Backspace close", x - w / 2 + 0.008f, y + 0.006f, 0.28f, 255, 255, 255, 255, false, 0f);
        }

        private static void DrawText(string text, float x, float y, float scale, int r, int g, int b, int a, bool rightAlign, float wrapEnd)
        {
            Function.Call(CM.SET_TEXT_FONT, 4);
            Function.Call(CM.SET_TEXT_SCALE, scale, scale);
            Function.Call(CM.SET_TEXT_COLOUR, r, g, b, a);
            if (rightAlign)
            {
                Function.Call(CM.SET_TEXT_WRAP, 0f, wrapEnd);
                Function.Call(CM.SET_TEXT_RIGHT_JUSTIFY, true);
            }
            Function.Call(CM.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(CM.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(CM.END_TEXT_COMMAND_DISPLAY_TEXT, x, y, 0);
        }
    }
}
